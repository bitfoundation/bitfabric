using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// One session against the deployment's api, as the web app's own requests make it: the same origin, the same
/// shared DTOs, a bearer token renewed with the refresh token before it runs out. It holds no session until
/// <see cref="SignIn"/>, and <see cref="SignOut(CancellationToken)"/> ends the one it holds: on a live deployment, a session left behind
/// stays signed in.
/// </summary>
public sealed class TestSiteApiClient : IAsyncDisposable
{
    private readonly SemaphoreSlim refreshGate = new(1, 1);
    private string? refreshToken;

    public TestSiteApiClient()
    {
        HttpClient = new HttpClient(new BearerTokenHandler(this) { InnerHandler = new HttpClientHandler() })
        {
            BaseAddress = TestSite.Api,
            Timeout = TimeSpan.FromMinutes(2)
        };

        HttpClient.DefaultRequestHeaders.Add("X-Origin", TestSite.WebAppOrigin);
        HttpClient.DefaultRequestHeaders.Add("X-App-Platform", nameof(AppPlatformType.Web));
    }

    /// <summary>Carries this client's session on every request it sends, <see cref="McpClient"/>'s too.</summary>
    public HttpClient HttpClient { get; }

    public string? AccessToken { get; private set; }

    public Guid SessionId => IAuthTokenProvider.ParseAccessToken(AccessToken, validateExpiry: false).GetSessionId();

    /// <summary>
    /// The answer of the sign-in endpoint: a session, or <see cref="SignInResponseDto.RequiresTwoFactor"/> and none. A
    /// refusal throws <see cref="TestSiteApiException"/>, which names the reason the api gave.
    /// </summary>
    public async Task<SignInResponseDto> SignIn(SignInRequestDto request, CancellationToken cancellationToken)
    {
        var response = await Post<SignInResponseDto>("api/v1/Identity/SignIn", request, cancellationToken);

        if (response.RequiresTwoFactor is false)
        {
            Keep(response);
        }

        return response;
    }

    /// <summary>Confirms a new account with the code mailed to it, which signs it in.</summary>
    public async Task ConfirmEmail(string email, string code, CancellationToken cancellationToken)
    {
        Keep(await Post<TokenResponseDto>("api/v1/Identity/ConfirmEmail", new ConfirmEmailRequestDto { Email = email, Token = code }, cancellationToken));
    }

    /// <summary>Renews the session with <paramref name="code"/>, the one the app mails for a step that needs a recent proof.</summary>
    public async Task EnterElevatedAccess(string code, CancellationToken cancellationToken)
    {
        await Refresh(code, cancellationToken);
    }

    public async Task SignOut(CancellationToken cancellationToken)
    {
        if (AccessToken is null)
            return;

        await Post("api/v1/User/SignOut", null, cancellationToken);

        AccessToken = refreshToken = null;
    }

    public async Task<T> Get<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(path, cancellationToken);

        await EnsureSuccess(response, cancellationToken);

        return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken))!;
    }

    public async Task Post(string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await HttpClient.PostAsJsonAsync(path, body, JsonSerializerOptions.Web, cancellationToken);

        await EnsureSuccess(response, cancellationToken);
    }

    public async Task<T> Post<T>(string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await HttpClient.PostAsJsonAsync(path, body, JsonSerializerOptions.Web, cancellationToken);

        await EnsureSuccess(response, cancellationToken);

        return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken))!;
    }

    /// <summary>Signs out whatever session this client still holds, never on a test's own token.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await SignOut(CancellationToken.None);
        }
        catch (Exception exp) when (exp is TestSiteApiException or HttpRequestException or TaskCanceledException)
        {
        }

        HttpClient.Dispose();
    }

    /// <summary>
    /// Signs out the session behind <paramref name="accessToken"/>, such as the one a browser page holds. A token that
    /// expired is renewed first with <paramref name="refreshToken"/>.
    /// </summary>
    public static async Task SignOut(string accessToken, string? refreshToken)
    {
        await using var client = new TestSiteApiClient();

        client.Keep(new() { AccessToken = accessToken, RefreshToken = refreshToken });

        await client.SignOut(CancellationToken.None);
    }

    private void Keep(TokenResponseDto tokens)
    {
        AccessToken = tokens.AccessToken;
        refreshToken = tokens.RefreshToken;
    }

    private async Task<string?> CurrentAccessToken(CancellationToken cancellationToken)
    {
        if (AccessToken is null || refreshToken is null || ExpiresSoon(AccessToken) is false)
            return AccessToken;

        await refreshGate.WaitAsync(cancellationToken);
        try
        {
            if (ExpiresSoon(AccessToken))
            {
                await SendRefresh(elevatedAccessToken: null, cancellationToken);
            }

            return AccessToken;
        }
        finally
        {
            refreshGate.Release();
        }
    }

    private async Task Refresh(string? elevatedAccessToken, CancellationToken cancellationToken)
    {
        await refreshGate.WaitAsync(cancellationToken);
        try
        {
            await SendRefresh(elevatedAccessToken, cancellationToken);
        }
        finally
        {
            refreshGate.Release();
        }
    }

    private async Task SendRefresh(string? elevatedAccessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, IIdentityController.RefreshUri)
        {
            Content = JsonContent.Create(new RefreshTokenRequestDto { RefreshToken = refreshToken, ElevatedAccessToken = elevatedAccessToken }, options: JsonSerializerOptions.Web)
        };
        request.Options.Set(BearerTokenHandler.Anonymous, true);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        await EnsureSuccess(response, cancellationToken);

        Keep((await response.Content.ReadFromJsonAsync<TokenResponseDto>(JsonSerializerOptions.Web, cancellationToken))!);
    }

    private static bool ExpiresSoon(string accessToken)
    {
        var expiresOn = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).FindFirst("exp")?.Value;

        return expiresOn is null || DateTimeOffset.FromUnixTimeSeconds(long.Parse(expiresOn, CultureInfo.InvariantCulture)) < DateTimeOffset.UtcNow.AddSeconds(30);
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        string? key = null;
        try
        {
            key = JsonNode.Parse(body)?["key"]?.GetValue<string>();
        }
        catch (JsonException)
        {
        }

        throw new TestSiteApiException(response.StatusCode, key, $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} answered {(int)response.StatusCode} {key}: {body[..Math.Min(body.Length, 500)]}");
    }

    private sealed class BearerTokenHandler(TestSiteApiClient client) : DelegatingHandler
    {
        public static readonly HttpRequestOptionsKey<bool> Anonymous = new(nameof(Anonymous));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Options.TryGetValue(Anonymous, out var anonymous) is false || anonymous is false)
            {
                if (await client.CurrentAccessToken(cancellationToken) is { } accessToken)
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                }
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}

/// <summary>A refusal of the api, with the key of the reason it gave, such as <c>InvalidUserCredentials</c>.</summary>
public sealed class TestSiteApiException(HttpStatusCode statusCode, string? key, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public string? Key { get; } = key;
}
