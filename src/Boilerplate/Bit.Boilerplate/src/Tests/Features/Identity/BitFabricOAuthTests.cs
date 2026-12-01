using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The way bit Fabric reads this app, end to end: it discovers <c>/bitfabric</c>'s protected resource metadata, gets the
/// <c>bitfabric</c> scope through the authorization code flow with PKCE, reads <c>/bitfabric/v1/health</c> and
/// <c>/bitfabric/v1/settings</c> with the token and renews it with the refresh token. A change that breaks any step stops
/// every bit Fabric connection to the app at once, while the app itself keeps working, so nothing else would show it.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class BitFabricOAuthTests
{
    public TestContext TestContext { get; set; } = default!;

    private const string TestClientId = "test-bit-fabric";
    private const string TestRedirectUri = "http://127.0.0.1:33418/callback";

    [TestMethod]
    public async Task AMonitor_Should_ConnectThroughOAuth_ReadTheHealthReport_AndRenewItsToken()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            // A real monitor's client id is the https url of its metadata document, which a loopback server can't fetch.
            configuration["OAuth:Clients:0:ClientId"] = TestClientId;
            configuration["OAuth:Clients:0:ClientName"] = "Test bit Fabric";
            configuration["OAuth:Clients:0:RedirectUris:0"] = TestRedirectUri;
        }).Start(TestContext.CancellationToken);

        var issuer = server.ApiAppAddress.ToString().TrimEnd('/');
        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { AllowAutoRedirect = false });

        using (var anonymous = await httpClient.GetAsync(BitFabricPaths.HealthV1.TrimStart('/'), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            var challenge = string.Join(' ', anonymous.Headers.WwwAuthenticate.Select(header => $"{header.Scheme} {header.Parameter}"));

            Assert.Contains($"resource_metadata=\"{issuer}/.well-known/oauth-protected-resource/bitfabric\"", challenge);
            Assert.Contains($"scope=\"{OAuthScopes.BitFabric}\"", challenge);
        }

        using (var metadata = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-protected-resource/bitfabric", TestContext.CancellationToken)))
        {
            Assert.AreEqual($"{issuer}/bitfabric", metadata.RootElement.GetProperty("resource").GetString());
            Assert.AreSequenceEqual([issuer], metadata.RootElement.GetProperty("authorization_servers").EnumerateArray().Select(item => item.GetString()).ToArray());
            Assert.AreSequenceEqual([OAuthScopes.BitFabric], metadata.RootElement.GetProperty("scopes_supported").EnumerateArray().Select(item => item.GetString()).ToArray());
            Assert.AreEqual(BitJsonVersion(), metadata.RootElement.GetProperty("bit_template_version").GetString(),
                "The version the build read from bit.json, so a monitor can tell an app made from bit-bp and its age.");
            Assert.AreEqual(AppEnvironment.Current, metadata.RootElement.GetProperty("bit_environment").GetString(),
                "The environment the deployment runs as, so a monitor adds it to its project under that name.");
        }

        using (var authorizationServer = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-authorization-server", TestContext.CancellationToken)))
        {
            Assert.AreEqual(issuer, authorizationServer.RootElement.GetProperty("issuer").GetString());
            Assert.AreEqual($"{issuer}/oauth/authorize", authorizationServer.RootElement.GetProperty("authorization_endpoint").GetString());
            Assert.AreEqual($"{issuer}/oauth/token", authorizationServer.RootElement.GetProperty("token_endpoint").GetString());
            Assert.Contains("S256", authorizationServer.RootElement.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(item => item.GetString()).ToArray());
            Assert.Contains("refresh_token", authorizationServer.RootElement.GetProperty("grant_types_supported").EnumerateArray().Select(item => item.GetString()).ToArray());
        }

        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var request = new OAuthAuthorizeRequestDto
        {
            ClientId = TestClientId,
            RedirectUri = TestRedirectUri,
            ResponseType = "code",
            Scope = OAuthScopes.BitFabric,
            State = "test-state",
            CodeChallenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            CodeChallengeMethod = "S256",
            Resource = $"{issuer}/bitfabric"
        };

        using (var authorize = await httpClient.GetAsync(QueryHelpers.AddQueryString("oauth/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = request.ClientId,
            ["redirect_uri"] = request.RedirectUri,
            ["response_type"] = request.ResponseType,
            ["scope"] = request.Scope,
            ["state"] = request.State,
            ["code_challenge"] = request.CodeChallenge,
            ["code_challenge_method"] = request.CodeChallengeMethod,
            ["resource"] = request.Resource
        }), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Redirect, authorize.StatusCode);
            Assert.Contains(PageUrls.OAuthConsent, authorize.Headers.Location?.OriginalString ?? "");
        }

        await using var client = server.CreateAppClient();
        var userId = await SignInWithTwoFactorAsGlobalAdmin(server, client);

        try
        {
            var oauthController = client.GetController<IOAuthController>();

            var consent = await oauthController.Review(request, TestContext.CancellationToken);
            Assert.AreSequenceEqual([OAuthScopes.BitFabric], consent.Scopes);

            var approval = await oauthController.Approve(request, TestContext.CancellationToken);
            var redirectQuery = QueryHelpers.ParseQuery(new Uri(approval.RedirectUrl).Query);

            Assert.AreEqual(request.State, redirectQuery["state"].ToString());
            Assert.AreEqual(issuer, redirectQuery["iss"].ToString());

            var (status, body) = await PostToken(server, new()
            {
                ["grant_type"] = "authorization_code",
                ["code"] = redirectQuery["code"].ToString(),
                ["client_id"] = TestClientId,
                ["redirect_uri"] = TestRedirectUri,
                ["code_verifier"] = verifier
            });

            Assert.AreEqual(HttpStatusCode.OK, status, $"The code exchange failed: {body}");

            using var granted = JsonDocument.Parse(body);
            var accessToken = granted.RootElement.GetProperty("access_token").GetString()!;
            var refreshToken = granted.RootElement.GetProperty("refresh_token").GetString()!;
            Assert.AreEqual(OAuthScopes.BitFabric, granted.RootElement.GetProperty("scope").GetString());

            await AssertReadsTheHealthReport(server, client, accessToken);
            await AssertReadsTheSettings(server, accessToken);

            (status, body) = await PostToken(server, new()
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
                ["client_id"] = TestClientId
            });

            Assert.AreEqual(HttpStatusCode.OK, status, $"The refresh failed: {body}");

            using var refreshed = JsonDocument.Parse(body);
            var newRefreshToken = refreshed.RootElement.GetProperty("refresh_token").GetString()!;
            Assert.AreNotEqual(refreshToken, newRefreshToken, "Refresh tokens rotate.");

            await AssertReadsTheHealthReport(server, client, refreshed.RootElement.GetProperty("access_token").GetString()!);

            // A refresh that can't succeed answers 400 invalid_grant, never 500: the monitor reconnects on the one and
            // retries later on the other, so telling them apart is what keeps it from retrying a dead approval forever.
            await AssertInvalidGrant(server, refreshToken, "The rotated-out refresh token, whose replay revokes the approval.");
            await AssertInvalidGrant(server, newRefreshToken, "The latest refresh token of an approval that was revoked, whose session row is gone.");
            await AssertInvalidGrant(server, "not-a-token", "A refresh token this server never issued.");
        }
        finally
        {
            await RevokeGlobalAdmin(server, userId);
        }
    }

    /// <summary>
    /// bit Fabric is listed under <c>OAuth:Clients</c> in appsettings.json, so its approval page no longer says nobody here
    /// vouched for it. Its client id is still the https address of its metadata document, which the configuration
    /// answers without fetching it, and it is held to the one redirect uri configured for it and to PKCE like any client.
    /// </summary>
    [TestMethod]
    public async Task BitFabricsOwnClient_Should_BeVouchedFor_AndHeldToItsConfiguredRedirectUri()
    {
        const string clientId = "https://api.bitfabric.co/api/v1/MonitoringClient/Metadata";
        const string redirectUri = "https://api.bitfabric.co/api/v1/MonitoringClient/Callback";

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            // Configured, it is never fetched; a fetch fails here, which would leave the client unidentified.
            services.AddHttpClient(OAuthClientResolver.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new NoFetchHandler());
        }).Start(TestContext.CancellationToken);

        var issuer = server.ApiAppAddress.ToString().TrimEnd('/');
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var request = new OAuthAuthorizeRequestDto
        {
            ClientId = clientId,
            RedirectUri = redirectUri,
            ResponseType = "code",
            Scope = OAuthScopes.BitFabric,
            State = "test-state",
            CodeChallenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            CodeChallengeMethod = "S256",
            Resource = $"{issuer}/bitfabric"
        };

        await using var client = server.CreateAppClient();
        var userId = await SignInWithTwoFactorAsGlobalAdmin(server, client);

        try
        {
            var oauthController = client.GetController<IOAuthController>();

            var consent = await oauthController.Review(request, TestContext.CancellationToken);

            Assert.IsTrue(consent.IsPreRegistered, "The consent page says a self-described application was vouched for by nobody here.");
            Assert.AreEqual("bit Fabric", consent.ClientName);
            Assert.AreEqual("api.bitfabric.co", consent.ClientOrigin);

            request.RedirectUri = "https://attacker.example/api/v1/MonitoringClient/Callback";

            await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(request, TestContext.CancellationToken),
                "A redirect uri other than the configured one would take the code elsewhere.");

            using (var httpClient = server.CreateRawHttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
            using (var authorize = await httpClient.GetAsync(QueryHelpers.AddQueryString("oauth/authorize", new Dictionary<string, string?>
            {
                ["client_id"] = request.ClientId,
                ["redirect_uri"] = request.RedirectUri,
                ["response_type"] = request.ResponseType,
                ["scope"] = request.Scope,
                ["state"] = request.State,
                ["code_challenge"] = request.CodeChallenge,
                ["code_challenge_method"] = request.CodeChallengeMethod,
                ["resource"] = request.Resource
            }), TestContext.CancellationToken))
            {
                var location = authorize.Headers.Location?.ToString() ?? "";

                Assert.DoesNotContain("attacker.example", location, "The error goes to the consent page, never to an unregistered redirect uri.");
                Assert.Contains($"{PageUrls.OAuthConsent}?error=invalid_redirect_uri", location);
            }

            request.RedirectUri = redirectUri;
            request.CodeChallengeMethod = "plain";

            await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(request, TestContext.CancellationToken),
                "A configured client still takes PKCE with S256.");
        }
        finally
        {
            await RevokeGlobalAdmin(server, userId);
        }
    }

    private sealed class NoFetchHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException($"A configured client's metadata document was fetched from {request.RequestUri}.");
    }

    private async Task AssertReadsTheHealthReport(AppTestServer server, AppClient client, string accessToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, BitFabricPaths.HealthV1.TrimStart('/'));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        // Unhealthy is a report too: a check that needs an outside service may fail on a developer's machine.
        Assert.IsTrue(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable,
            $"The token should read {BitFabricPaths.HealthV1}, but it answered {(int)response.StatusCode}.");

        var report = await response.Content.ReadFromJsonAsync(
            client.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);

        Assert.IsNotNull(report);
        Assert.IsNotEmpty(report.Entries, "The report lists every check.");
    }

    /// <summary>
    /// The settings lie beneath the <c>/bitfabric</c> resource, so the token bit Fabric already holds reads them too,
    /// with no second approval (See BitFabricSettingsDto).
    /// </summary>
    private async Task AssertReadsTheSettings(AppTestServer server, string accessToken)
    {
        using var httpClient = server.CreateRawHttpClient();

        using (var anonymous = await httpClient.GetAsync(BitFabricPaths.SettingsV1.TrimStart('/'), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            var challenge = string.Join(' ', anonymous.Headers.WwwAuthenticate.Select(header => $"{header.Scheme} {header.Parameter}"));

            Assert.Contains($"resource_metadata=\"{server.ApiAppAddress.ToString().TrimEnd('/')}/.well-known/oauth-protected-resource/bitfabric\"", challenge,
                "A reader that meets the settings first is sent to the resource whose token reads them.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, BitFabricPaths.SettingsV1.TrimStart('/'));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"The token should read {BitFabricPaths.SettingsV1}: {body}");

        using var settings = JsonDocument.Parse(body);
        Assert.IsTrue(settings.RootElement.GetProperty("caching").TryGetProperty("outputCachingEnabled", out _), body);
        Assert.AreEqual(BitJsonVersion(), settings.RootElement.GetProperty("template").GetProperty("version").GetString(), body);
    }

    private async Task AssertInvalidGrant(AppTestServer server, string refreshToken, string what)
    {
        var (status, body) = await PostToken(server, new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = TestClientId
        });

        Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{what} Body: {body}");
        Assert.AreEqual("invalid_grant", JsonDocument.Parse(body).RootElement.GetProperty("error").GetString(), what);
    }

    private async Task<(HttpStatusCode Status, string Body)> PostToken(AppTestServer server, Dictionary<string, string> form)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var content = new FormUrlEncodedContent(form);
        using var response = await httpClient.PostAsync("oauth/token", content, TestContext.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    /// <summary>
    /// Granting <c>bitfabric</c> takes <c>Operations_View</c> and a session that signed in with two factor. The seeded
    /// account has no two factor and other tests sign in with its password alone, so this makes an account of its own,
    /// global admin, with two factor on, and signs in with its password and a recovery code.
    /// </summary>
    private async Task<Guid> SignInWithTwoFactorAsGlobalAdmin(AppTestServer server, AppClient client)
    {
        const string password = "P@ssw0rdP@ssw0rd";
        var email = $"{Guid.NewGuid():N}@bitfabric.test";
        string recoveryCode;
        Guid userId;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var user = new User { Email = email, UserName = email, EmailConfirmed = true, LockoutEnabled = true };
            var created = await userManager.CreateAsync(user, password);
            Assert.IsTrue(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Description)));

            await userManager.ResetAuthenticatorKeyAsync(user);
            await userManager.SetTwoFactorEnabledAsync(user, true);
            recoveryCode = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 1))!.Single();

            var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);
            await dbContext.UserRoles.AddAsync(new UserRole { UserId = user.Id, RoleId = globalAdminRoleId }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);

            userId = user.Id;
        }

        try
        {
            var requiresTwoFactor = await client.AuthManager.SignIn(new() { Email = email, Password = password, TwoFactorCode = recoveryCode }, TestContext.CancellationToken);
            Assert.IsFalse(requiresTwoFactor, "The recovery code should have completed the two factor sign-in.");
        }
        catch
        {
            await RevokeGlobalAdmin(server, userId);
            throw;
        }

        return userId;
    }

    private static async Task RevokeGlobalAdmin(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync();

        await dbContext.UserRoles.Where(userRole => userRole.UserId == userId && userRole.RoleId == globalAdminRoleId).ExecuteDeleteAsync();
    }

    private static string? BitJsonVersion()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && File.Exists(Path.Combine(directory.FullName, "bit.json")) is false)
        {
            directory = directory.Parent;
        }

        Assert.IsNotNull(directory, "No bit.json above the test binaries.");

        using var bitJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "bit.json")));

        return bitJson.RootElement.GetProperty("version").GetString();
    }
}
