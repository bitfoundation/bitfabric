//+:cnd:noEmit
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.WebUtilities;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;

namespace Boilerplate.Tests.Features.Identity.OAuth;

/// <summary>
/// An MCP client of the test's own, and the steps of the authorization code flow it takes: the request it sends to
/// <c>/oauth/authorize</c>, its PKCE pair and the code it exchanges at <c>/oauth/token</c>, the way a real client does.
/// <para>
/// Registered in <c>OAuth:Clients</c> because the other way in, a Client ID Metadata Document, is fetched over https from
/// a host the client owns, which a loopback test server cannot be. At index 1, after the bit Fabric client appsettings.json
/// lists at index 0, which a setting at index 0 would replace.
/// </para>
/// </summary>
internal static class OAuthTestClient
{
    public const string ClientId = "test-mcp-client";
    public const string ClientName = "Test MCP Client";
    public const string RedirectUri = "http://127.0.0.1:33418/callback";

    public static void Register(ConfigurationManager configuration, string clientId = ClientId)
    {
        configuration["OAuth:Clients:1:ClientId"] = clientId;
        configuration["OAuth:Clients:1:ClientName"] = ClientName;
        configuration["OAuth:Clients:1:RedirectUris:0"] = RedirectUri;
    }

    /// <summary>The url a client reaches this server at, which is what the tokens it gets carry as their issuer.</summary>
    public static string Issuer(AppTestServer server) => server.ApiAppAddress.ToString().TrimEnd('/');

    public static OAuthAuthorizeRequestDto Request(AppTestServer server, string codeChallenge, string? scope = OAuthScopes.DevMcp, string resourcePath = "/dev-mcp", string clientId = ClientId) => new()
    {
        ClientId = clientId,
        RedirectUri = RedirectUri,
        ResponseType = "code",
        Scope = scope,
        State = "test-state",
        CodeChallenge = codeChallenge,
        CodeChallengeMethod = "S256",
        Resource = $"{Issuer(server)}{resourcePath}"
    };

    /// <summary>The query <paramref name="request"/> reaches <c>/oauth/authorize</c> with, as a client's browser opens it.</summary>
    public static string AuthorizeUrl(OAuthAuthorizeRequestDto request) => QueryHelpers.AddQueryString("oauth/authorize", new Dictionary<string, string?>
    {
        ["client_id"] = request.ClientId,
        ["redirect_uri"] = request.RedirectUri,
        ["response_type"] = request.ResponseType,
        ["scope"] = request.Scope,
        ["state"] = request.State,
        ["code_challenge"] = request.CodeChallenge,
        ["code_challenge_method"] = request.CodeChallengeMethod,
        ["resource"] = request.Resource
    });

    public static (string Verifier, string Challenge) NewPkcePair()
    {
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return (verifier, challenge);
    }

    /// <summary>
    /// A form post with no Authorization header, as a client sends it - what AutoCsrfProtectionFilter would refuse, which is
    /// why the token endpoint is a minimal api.
    /// </summary>
    public static Task<(HttpStatusCode Status, string Body)> PostToken(AppTestServer server, Dictionary<string, string> form, CancellationToken cancellationToken) =>
        Post(server, "oauth/token", form, cancellationToken);

    /// <summary>Hands an approval back, as a client that no longer needs it does (RFC 7009).</summary>
    public static async Task<HttpStatusCode> Revoke(AppTestServer server, string token, CancellationToken cancellationToken, string clientId = ClientId) =>
        (await Post(server, "oauth/revoke", new() { ["token"] = token, ["client_id"] = clientId }, cancellationToken)).Status;

    private static async Task<(HttpStatusCode Status, string Body)> Post(AppTestServer server, string path, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var content = new FormUrlEncodedContent(form);
        using var response = await httpClient.PostAsync(path, content, cancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>Exchanges the code an approval redirected with, and fails unless the token endpoint answers with a token.</summary>
    public static async Task<JsonElement> ExchangeCode(AppTestServer server, string approvalRedirectUrl, string codeVerifier, CancellationToken cancellationToken,
        string clientId = ClientId, string redirectUri = RedirectUri, string? resource = null)
    {
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryValueOf(approvalRedirectUrl, "code") ?? throw new AssertFailedException($"The approval redirected with no code: {approvalRedirectUrl}"),
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["code_verifier"] = codeVerifier
        };

        if (resource is not null)
        {
            form["resource"] = resource;
        }

        var (status, body) = await PostToken(server, form, cancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, status, $"The token exchange failed: {body}");

        return JsonDocument.Parse(body).RootElement.Clone();
    }

    public static Task<(HttpStatusCode Status, string Body)> Refresh(AppTestServer server, string refreshToken, CancellationToken cancellationToken, string clientId = ClientId) =>
        PostToken(server, new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId
        }, cancellationToken);

    public static string? QueryValueOf(string url, string key)
    {
        return QueryHelpers.ParseQuery(new Uri(url).Query).TryGetValue(key, out var value) ? value.ToString() : null;
    }

    public static Guid SessionIdOf(string accessToken)
    {
        return Guid.Parse(new JwtSecurityToken(accessToken).Claims.Single(claim => claim.Type is AppClaimTypes.SESSION_ID).Value);
    }

    //#if (multitenant == true)
    public static string? TenantIdOf(string accessToken)
    {
        return new JwtSecurityToken(accessToken).Claims.SingleOrDefault(claim => claim.Type is AppClaimTypes.TENANT_ID)?.Value;
    }
    //#endif

    /// <summary>The status <paramref name="path"/> answers a GET carrying <paramref name="accessToken"/> as its bearer token.</summary>
    public static async Task<HttpStatusCode> StatusWith(AppTestServer server, string path, string accessToken, CancellationToken cancellationToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        return response.StatusCode;
    }

    /// <summary>What a 401 tells a client about where to get a token, as one line.</summary>
    public static string ChallengeOf(HttpResponseMessage response)
    {
        return string.Join(' ', response.Headers.WwwAuthenticate.Select(header => $"{header.Scheme} {header.Parameter}"));
    }
}
