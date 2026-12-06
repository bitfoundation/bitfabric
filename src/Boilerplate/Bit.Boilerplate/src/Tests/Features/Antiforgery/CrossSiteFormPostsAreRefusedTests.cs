//+:cnd:noEmit
using Microsoft.AspNetCore.Antiforgery;

namespace Boilerplate.Tests.Features.Antiforgery;

/// <summary>
/// A page on another site can make the browser post a form to the app with the user's cookies. Such a post - the cookie
/// alone, or with an antiforgery token issued to someone else - changes nothing; the app's own clients, which send the
/// token in a header, and a form the app rendered for the user, go through. Shown on her profile picture's upload.
/// </summary>
[TestClass]
public partial class CrossSiteFormPostsAreRefusedTests
{
    private const string UploadProfilePicture = "api/v1/Attachment/UploadUserProfileImage";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task CrossSiteFormPostsAreRefused()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        var accessTokenCookie = $"access_token={accessToken}";

        // Cookies are sent by hand, as a browser posting another site's form sends them, and redirects aren't followed.
        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });

        // The cookie alone, which is all another site's form carries, changes nothing.
        using (var response = await PostPicture(httpClient, cookies: accessTokenCookie))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.IsFalse(await HasProfilePicture(server, userId), "A cross-site form post changed her picture.");
        }

        // Nor does it with a real antiforgery token issued to somebody else, here an anonymous visitor.
        var (anonymousCookie, anonymousToken) = AnonymousVisitorsToken(server);
        using (var response = await PostPicture(httpClient, cookies: $"{accessTokenCookie}; {anonymousCookie}", token: anonymousToken))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.IsFalse(await HasProfilePicture(server, userId), "A form post with another visitor's token changed her picture.");
        }

        //#if (api == "Integrated")
        // A form the app rendered for her carries her own token, and goes through.
        var (ownCookie, ownToken) = await TokenOfAFormRenderedFor(httpClient, accessTokenCookie, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");
        using (var response = await PostPicture(httpClient, cookies: $"{accessTokenCookie}; {ownCookie}", token: ownToken))
        {
            response.EnsureSuccessStatusCode();
            Assert.IsTrue(await HasProfilePicture(server, userId));
        }
        //#endif

        // The app's own clients send the token in a header, which no other site can make a browser do, and go through.
        using (var response = await PostPicture(httpClient, bearer: accessToken))
        {
            response.EnsureSuccessStatusCode();
            Assert.IsTrue(await HasProfilePicture(server, userId));
        }
    }

    private async Task<HttpResponseMessage> PostPicture(HttpClient httpClient, string? cookies = null, string? token = null, string? bearer = null)
    {
        using var form = new MultipartFormDataContent();
        var picture = new ByteArrayContent(TestImageFactory.Solid(TestImageFactory.Red, 64, 64));
        picture.Headers.ContentType = new("image/png");
        form.Add(picture, "file", "picture.png");

        if (token is not null)
        {
            form.Add(new StringContent(token), "__RequestVerificationToken");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, UploadProfilePicture) { Content = form };

        if (cookies is not null)
        {
            request.Headers.Add("Cookie", cookies);
        }

        if (bearer is not null)
        {
            request.Headers.Authorization = new("Bearer", bearer);
        }

        return await httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    /// <summary>The cookie and the form token the app's antiforgery issues to a visitor who isn't signed in.</summary>
    private static (string Cookie, string Token) AnonymousVisitorsToken(AppTestServer server)
    {
        var httpContext = new DefaultHttpContext { RequestServices = server.ApiApp.Services };
        var tokens = server.ApiApp.Services.GetRequiredService<IAntiforgery>().GetAndStoreTokens(httpContext);

        var cookie = httpContext.Response.Headers.SetCookie.Select(value => value!.Split(';')[0]).FirstOrDefault(value => value.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));

        Assert.IsNotNull(cookie);
        Assert.IsNotNull(tokens.RequestToken);

        return (cookie, tokens.RequestToken);
    }

    //#if (api == "Integrated")
    /// <summary>The cookie and the form token of the page at <paramref name="path"/>, rendered for whoever <paramref name="cookies"/> sign in.</summary>
    private async Task<(string Cookie, string Token)> TokenOfAFormRenderedFor(HttpClient httpClient, string cookies, string path)
    {
        HttpResponseMessage response;

        // A link without a culture is redirected to one with it, and the cookie has to come along.
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("Cookie", cookies);

            response = await httpClient.SendAsync(request, TestContext.CancellationToken);

            if (response.Headers.Location is not { } location || redirects is 3)
                break;

            path = location.ToString();
            response.Dispose();
        }

        using (response)
        {
            var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, html);

            var cookie = response.Headers.TryGetValues("Set-Cookie", out var setCookies)
                ? setCookies.Select(value => value.Split(';')[0]).FirstOrDefault(value => value.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal))
                : null;
            Assert.IsNotNull(cookie, $"{path} set no antiforgery cookie.");

            var token = FormToken().Match(html);
            Assert.IsTrue(token.Success, $"{path} rendered no form with an antiforgery token.");

            return (cookie, WebUtility.HtmlDecode(token.Groups["token"].Value));
        }
    }

    [GeneratedRegex("""name="__RequestVerificationToken" value="(?<token>[^"]+)""")]
    private static partial Regex FormToken();
    //#endif

    private async Task<bool> HasProfilePicture(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments.AnyAsync(attachment => attachment.Id == userId, TestContext.CancellationToken);
    }
}
