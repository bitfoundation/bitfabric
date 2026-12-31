using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Shared.Features.Monitoring;
using Hangfire;
using Microsoft.AspNetCore.DataProtection;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Services;

/// <summary>
/// bit Fabric as an OAuth client of its customers' apps (bitfabric-internal/specs/monitoring.md, Connecting a project).
/// Its client id is the https address of its own client metadata document (CIMD), which every app made from the template
/// accepts without registration, and it asks for the <c>bitfabric</c> scope on the <c>/bitfabric</c> resource with PKCE,
/// nothing else. A token never reads the failures' error texts: they stay in the app.
/// </summary>
public partial class MonitoringOAuthClient(AppDbContext dbContext,
    IHttpClientFactory httpClientFactory,
    IDataProtectionProvider dataProtectionProvider,
    IBackgroundJobClient backgroundJobClient,
    ServerApiSettings settings,
    TimeProvider timeProvider,
    ILogger<MonitoringOAuthClient> logger)
{
    /// <summary>
    /// Where a customer's app sends the browser back after its approval page: bit Fabric's api, which hands the answer to
    /// the add page that opened that page beside it (See MonitoringClientController.Callback).
    /// </summary>
    public const string CallbackPath = "/api/v1/MonitoringClient/Callback";

    /// <summary>Where this server serves its client metadata document (See MonitoringClientController).</summary>
    public const string MetadataPath = "/api/v1/MonitoringClient/Metadata";

    /// <summary>
    /// The scope bit Fabric is granted on an app made from the template (See OAuthScopes.BitFabric): one approval for
    /// everything it reads under <c>/bitfabric</c>.
    /// </summary>
    public const string BitFabricScope = "bitfabric";

    private IDataProtector Protector => field ??= dataProtectionProvider.CreateProtector("Bit.Fabric.Monitoring.Tokens");

    /// <summary>The client id: the configured one, or the address of the metadata document on this server.</summary>
    public string ClientIdFor(string serverBaseUrl) => settings.Monitoring.ClientId ?? $"{serverBaseUrl.TrimEnd('/')}{MetadataPath}";

    public string Protect(string token) => Protector.Protect(token);

    public string Unprotect(string protectedToken) => Protector.Unprotect(protectedToken);

    /// <summary>A PKCE verifier and its S256 challenge (RFC 7636).</summary>
    public static (string Verifier, string Challenge) CreatePkce()
    {
        var verifier = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return (verifier, challenge);
    }

    /// <summary>
    /// An https address, or http where <see cref="MonitoringOptions.AllowLocalAddresses"/> lets it be, as the app's own address
    /// is (See ProjectAddressProbe.Normalize). Every address an app's sign-in names has to be one.
    /// </summary>
    public bool IsWebAddress(string? address) => Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && (uri.Scheme is "https" || (uri.Scheme is "http" && settings.Monitoring.AllowLocalAddresses));

    /// <summary>The customer app's authorization server metadata (RFC 8414), read from the issuer its resource names.</summary>
    public async Task<AuthorizationServerMetadata?> ReadAuthorizationServer(string issuer, CancellationToken cancellationToken)
    {
        if (IsWebAddress(issuer) is false)
            return null;

        AuthorizationServerMetadata? metadata;

        try
        {
            var http = httpClientFactory.CreateClient(MonitoringHttp.ClientName);
            using var response = await http.GetAsync($"{issuer.TrimEnd('/')}/.well-known/oauth-authorization-server", cancellationToken);

            if (response.IsSuccessStatusCode is false)
                return null;

            metadata = await response.Content.ReadFromJsonAsync(MonitoringJsonContext.Default.AuthorizationServerMetadata, cancellationToken);
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            logger.LogInformation("No sign-in to read at {Issuer}: {Reason}", issuer, exp.Message);
            return null;
        }

        // RFC 8414 §3.3: the document must name the issuer it was read from, or it may be another server's.
        return metadata is not null && string.Equals(metadata.Issuer?.TrimEnd('/'), issuer.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            && IsWebAddress(metadata.AuthorizationEndpoint)
            && IsWebAddress(metadata.TokenEndpoint)
            ? metadata
            : null;
    }

    /// <summary>
    /// The token endpoint's answer to a code (authorization_code) or a refresh (refresh_token), or why it refused. Only an
    /// OAuth error the app wrote itself (RFC 6749 §5.2) is a refusal; a server error, a 404, no answer in time, no answer at
    /// all or one that isn't JSON, such as a proxy's page during a deployment, may pass, so it is
    /// <see cref="TokenResult.IsTemporary"/>.
    /// </summary>
    public async Task<TokenResult> RequestToken(string tokenEndpoint, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        var http = httpClientFactory.CreateClient(MonitoringHttp.ClientName);

        using var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint) { Content = new FormUrlEncodedContent(form) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpStatusCode status;
        TokenResponse? answer = null;

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            status = response.StatusCode;

            if (response.Content.Headers.ContentType?.MediaType is "application/json")
            {
                answer = await response.Content.ReadFromJsonAsync(MonitoringJsonContext.Default.TokenResponse, cancellationToken);
            }
        }
        catch (Exception exp) when (exp is HttpRequestException or JsonException || (exp is TaskCanceledException && cancellationToken.IsCancellationRequested is false))
        {
            return new(null, exp is TaskCanceledException ? "timeout" : "no answer", null, null, IsTemporary: true, exp);
        }

        if ((int)status is >= 200 and < 300 && answer?.AccessToken is not null)
            return new(answer, null, null, status, IsTemporary: false);

        // The app's own refusal names its error; anything else is the way to it, or its server, failing for now.
        var isRefusal = (int)status is >= 400 and < 500 && status is not HttpStatusCode.NotFound && string.IsNullOrEmpty(answer?.Error) is false;

        return new(null, answer?.Error ?? $"HTTP {(int)status}", answer?.ErrorDescription, status, IsTemporary: isRefusal is false);
    }

    /// <summary>
    /// Hands the connection's approval back to the app once bit Fabric no longer uses it, in the background, so an app that
    /// doesn't answer holds nothing up. The token goes to the job as it is stored, protected.
    /// </summary>
    public void HandBack(ProjectConnection? connection)
    {
        if (connection is { Issuer: { } issuer, ClientId: { } clientId, ProtectedRefreshToken: { } token })
        {
            backgroundJobClient.Enqueue<MonitoringOAuthClient>(client => client.Revoke(issuer, clientId, token, default));
        }
    }

    /// <summary>
    /// Ends the approval at the address the app's metadata names for it (RFC 7009), if it names one. An app that doesn't answer
    /// is asked a few more times; after that the approval ends as it expires there.
    /// </summary>
    [AutomaticRetry(Attempts = 5, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
    public async Task Revoke(string issuer, string clientId, string protectedRefreshToken, CancellationToken cancellationToken)
    {
        var metadata = await ReadAuthorizationServer(issuer, cancellationToken)
            ?? throw new HttpRequestException($"{issuer} doesn't say where its approvals end.");

        if (IsWebAddress(metadata.RevocationEndpoint) is false)
            return;

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = Unprotect(protectedRefreshToken),
            ["token_type_hint"] = "refresh_token",
            ["client_id"] = clientId
        });

        using var response = await httpClientFactory.CreateClient(MonitoringHttp.ClientName).PostAsync(metadata.RevocationEndpoint, form, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Stores a token answer on the connection. A refresh rotates the refresh token, so the new one replaces the old,
    /// and an answer without one keeps the old (RFC 6749 §6).
    /// </summary>
    public void Store(ProjectConnection connection, TokenResponse answer)
    {
        connection.ProtectedAccessToken = Protect(answer.AccessToken!);

        if (string.IsNullOrEmpty(answer.RefreshToken) is false)
        {
            connection.ProtectedRefreshToken = Protect(answer.RefreshToken);
        }

        connection.AccessTokenExpiresAt = timeProvider.GetUtcNow().AddSeconds(Math.Max(60, answer.ExpiresIn ?? 300));

        if (string.IsNullOrEmpty(answer.Scope) is false)
        {
            connection.Scopes = answer.Scope;
        }
    }

    /// <summary>
    /// A fresh access token for the connection: the stored one while it has more than a minute left, else one from its
    /// refresh token. Without one, why: a problem that needs someone to reconnect, or a temporary one the next round tries
    /// again, which keeps the refresh token (bitfabric-internal/specs/monitoring.md, Monitoring keeps watching when the
    /// approval breaks).
    /// <para>
    /// The app replaces the refresh token as it answers, so a renewal, once asked for, is finished and saved by itself,
    /// whatever becomes of the round, its cancellation included.
    /// </para>
    /// </summary>
    public async Task<AccessTokenResult> GetAccessToken(ProjectConnection connection, bool forceRefresh)
    {
        string? refreshToken;

        try
        {
            if (forceRefresh is false && connection.AccessTokenExpiresAt > timeProvider.GetUtcNow().AddMinutes(1))
                return new(Unprotect(connection.ProtectedAccessToken!), null, false);

            refreshToken = connection.ProtectedRefreshToken is null ? null : Unprotect(connection.ProtectedRefreshToken);
        }
        catch (CryptographicException exp)
        {
            // This server's Data Protection keys were reset, so the tokens are lost and only a new approval helps.
            logger.LogWarning(exp, "The stored tokens of project {MonitoringId} can't be read.", connection.MonitoringId);
            refreshToken = null;
        }

        if (refreshToken is null)
            return new(null, ProjectConnectionProblems.Of(ProjectConnectionProblems.ApprovalExpired), false);

        var result = await RequestToken(connection.TokenEndpoint!, new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = connection.ClientId!,
            ["resource"] = connection.Resource!
        }, CancellationToken.None);

        if (result.Answer is null)
        {
            // The stored reason goes once the connection heals.
            logger.LogWarning(result.Exception, "Renewing the approval of project {MonitoringId} at {TokenEndpoint} failed: {Error} {Description}",
                connection.MonitoringId, connection.TokenEndpoint, result.Error, result.ErrorDescription);
            return new(null, ProblemOf(result), result.IsTemporary);
        }

        Store(connection, result.Answer);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return new(result.Answer.AccessToken, null, false);
    }

    /// <summary>
    /// Why a refresh failed, as a code put in each reader's words when it's read (See ProjectConnectionProblems).
    /// invalid_grant means the app doesn't know the approval anymore: withdrawn, or its data reset. A temporary failure
    /// names what was seen, for when it has lasted an hour (See ProjectProber).
    /// </summary>
    private static string ProblemOf(TokenResult result)
    {
        if (result.IsTemporary)
            return MonitoringHttp.IsGone(result.Status)
                ? ProjectConnectionProblems.Of(ProjectConnectionProblems.ReportGone)
                : ProjectConnectionProblems.Of(ProjectConnectionProblems.ServerError, result.Error);

        // Any other refusal, such as invalid_client, is about bit Fabric's client rather than the approval: named by its error.
        if (result.Error is not "invalid_grant")
            return ProjectConnectionProblems.Of(ProjectConnectionProblems.RenewRefused, result.Error);

        // The app's own reason as it said it, when it gave one, such as the template's "The approval was revoked.".
        return result.ErrorDescription?.Trim() is { Length: > 0 } reason
            ? ProjectConnectionProblems.Of(ProjectConnectionProblems.NoLongerAccepted, reason)
            : ProjectConnectionProblems.Of(ProjectConnectionProblems.ApprovalWithdrawn);
    }
}

/// <param name="Status">The token endpoint's status code; null when it gave no answer.</param>
/// <param name="IsTemporary">Not a refusal of the app's own, so the next round tries again (See RequestToken).</param>
/// <param name="Exception">What kept the answer from coming, for the log.</param>
public sealed record TokenResult(TokenResponse? Answer, string? Error, string? ErrorDescription, HttpStatusCode? Status, bool IsTemporary, Exception? Exception = null);

/// <param name="Problem">Why there is no token, as a ProjectConnectionProblems code.</param>
/// <param name="IsTemporary">The problem may pass, so the approval is kept and tried again.</param>
public sealed record AccessTokenResult(string? AccessToken, string? Problem, bool IsTemporary);

public sealed class AuthorizationServerMetadata
{
    [JsonPropertyName("issuer")] public string? Issuer { get; set; }

    [JsonPropertyName("authorization_endpoint")] public string? AuthorizationEndpoint { get; set; }

    [JsonPropertyName("token_endpoint")] public string? TokenEndpoint { get; set; }

    /// <summary>Where an approval is handed back; null from a template made before it had one.</summary>
    [JsonPropertyName("revocation_endpoint")] public string? RevocationEndpoint { get; set; }

    [JsonPropertyName("code_challenge_methods_supported")] public string[]? CodeChallengeMethodsSupported { get; set; }
}

public sealed class ProtectedResourceMetadata
{
    [JsonPropertyName("resource")] public string? Resource { get; set; }

    [JsonPropertyName("authorization_servers")] public string[]? AuthorizationServers { get; set; }

    [JsonPropertyName("scopes_supported")] public string[]? ScopesSupported { get; set; }

    /// <summary>The template says it made the app, and which version ("unknown" without it).</summary>
    [JsonPropertyName("bit_template_version")] public string? BitTemplateVersion { get; set => field = ProjectProber.Truncate(value, 32); }

    /// <summary>The environment the app's server says it runs as, such as Test; null from a template made before it said.</summary>
    [JsonPropertyName("bit_environment")] public string? BitEnvironment { get; set; }
}

/// <summary>The app's own texts are cut to what their columns hold as they're read, since a longer one would keep every round from being saved.</summary>
public sealed class TokenResponse
{
    [JsonPropertyName("access_token")] public string? AccessToken { get; set; }

    [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }

    [JsonPropertyName("expires_in")] public int? ExpiresIn { get; set; }

    [JsonPropertyName("scope")] public string? Scope { get; set => field = ProjectProber.Truncate(value, 200); }

    [JsonPropertyName("error")] public string? Error { get; set => field = ProjectProber.Truncate(value, 300); }

    [JsonPropertyName("error_description")] public string? ErrorDescription { get; set => field = ProjectProber.Truncate(value, 300); }
}

/// <summary>A client metadata document (CIMD) as bit Fabric serves its own.</summary>
public sealed class MonitoringClientMetadata
{
    [JsonPropertyName("client_id")] public string? ClientId { get; set; }

    [JsonPropertyName("client_name")] public string? ClientName { get; set; }

    [JsonPropertyName("client_uri")] public string? ClientUri { get; set; }

    [JsonPropertyName("redirect_uris")] public string[] RedirectUris { get; set; } = [];

    [JsonPropertyName("grant_types")] public string[] GrantTypes { get; set; } = [];

    [JsonPropertyName("response_types")] public string[] ResponseTypes { get; set; } = [];

    [JsonPropertyName("token_endpoint_auth_method")] public string? TokenEndpointAuthMethod { get; set; }

    [JsonPropertyName("scope")] public string? Scope { get; set; }
}

/// <summary>The state an approval in progress keeps between StartConnect and CompleteConnect, keyed by its <c>state</c>.</summary>
public sealed class PendingConnection
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string? Address { get; set; }
    public string? ServerAddress { get; set; }
    public string? Name { get; set; }
    /// <summary>The project the environment joins; null for a new one named <see cref="Name"/>.</summary>
    public Guid? ProjectId { get; set; }
    /// <summary>The environment to reconnect; null when adding one.</summary>
    public Guid? MonitoringId { get; set; }
    public string? Environment { get; set; }
    public string? TemplateVersion { get; set; }
    public bool HasStaticFrontEnd { get; set; }
    public string? Issuer { get; set; }
    public string? TokenEndpoint { get; set; }
    public string? Resource { get; set; }
    public string? Scopes { get; set; }
    public string? ClientId { get; set; }
    public string? RedirectUri { get; set; }
    public string? CodeVerifier { get; set; }

    /// <summary>The native app's local server the answer goes back to, as external sign-in's does (See ILocalHttpServer).</summary>
    public int? LocalHttpPort { get; set; }
    public string? LocalHttpNonce { get; set; }
}

/// <summary>What a template app's front end says at <c>/.well-known/bit-app/v1.json</c> (See ProjectAddressProbe).</summary>
public sealed class BitAppDocument
{
    /// <summary>Where the app's <c>/bitfabric/v1/health</c> and its OAuth metadata live.</summary>
    [JsonPropertyName("server")] public string? Server { get; set; }

    /// <summary><c>server</c> when Server.Web renders the pages, <c>static</c> for a statically hosted front end.</summary>
    [JsonPropertyName("front_end")] public string? FrontEnd { get; set; }

    /// <summary>The app's web app manifest, which names it.</summary>
    [JsonPropertyName("manifest")] public string? Manifest { get; set; }
}

/// <summary>The part of a W3C web app manifest bit Fabric reads.</summary>
public sealed class WebAppManifest
{
    [JsonPropertyName("name")] public string? Name { get; set; }

    [JsonPropertyName("short_name")] public string? ShortName { get; set; }

    [JsonPropertyName("icons")] public WebAppManifestIcon[]? Icons { get; set; }
}

/// <summary>One of a web app manifest's icons: <c>sizes</c> such as "192x192 512x512" or "any", <c>purpose</c> such as "any maskable".</summary>
public sealed class WebAppManifestIcon
{
    [JsonPropertyName("src")] public string? Src { get; set; }

    [JsonPropertyName("sizes")] public string? Sizes { get; set; }

    [JsonPropertyName("type")] public string? Type { get; set; }

    [JsonPropertyName("purpose")] public string? Purpose { get; set; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(BitAppDocument))]
[JsonSerializable(typeof(WebAppManifest))]
[JsonSerializable(typeof(AuthorizationServerMetadata))]
[JsonSerializable(typeof(ProtectedResourceMetadata))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(MonitoringClientMetadata))]
[JsonSerializable(typeof(PendingConnection))]
public partial class MonitoringJsonContext : JsonSerializerContext;
