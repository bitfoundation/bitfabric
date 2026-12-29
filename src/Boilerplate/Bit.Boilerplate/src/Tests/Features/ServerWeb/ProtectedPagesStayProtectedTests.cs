using System.Buffers.Text;

namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass]
public class ProtectedPagesStayProtectedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Whenever a page renders on the server - under BlazorSsr, or pre-rendered - the server keeps the page's
    /// <c>[Authorize]</c>: past it, the page would read its user from the <c>access_token</c> cookie without checking its
    /// signature, so a forged cookie would get anyone the page. Only when nothing renders on the server does an anonymous
    /// visitor get the app's shell, whose sign-in the client then shows, rather than a bare 401.
    /// </summary>
    [TestMethod]
    public async Task ProtectedPagesStayProtected()
    {
        var forgedAccessToken = ForgeAccessToken();

        foreach (var (blazorMode, prerenderEnabled) in new[] { (nameof(BlazorWebAppMode.BlazorSsr), false), (nameof(BlazorWebAppMode.BlazorServer), true) })
        {
            await using var server = new AppTestServer();
            await server.Build(configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = blazorMode;
                configuration["WebAppRender:PrerenderEnabled"] = $"{prerenderEnabled}";
            }).Start(TestContext.CancellationToken);

            using var response = await GetSettingsPage(server, forgedAccessToken);

            Assert.AreNotEqual(HttpStatusCode.OK, response.StatusCode, $"Under {blazorMode} (pre-rendering {prerenderEnabled}) a forged access_token cookie gets a protected page.");
        }

        await using (var server = new AppTestServer())
        {
            await server.Build(configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
                configuration["WebAppRender:PrerenderEnabled"] = "false";
            }).Start(TestContext.CancellationToken);

            using var response = await GetSettingsPage(server, accessToken: null);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "With nothing rendered on the server, an anonymous visitor following a link to a protected page gets a 401 instead of the app's sign-in.");

            // As when an admin turns it on in the App settings page.
            server.WebApp.Configuration.SavedAppSettings!.Set([new("WebAppRender:PrerenderEnabled", "true")]);

            using var prerendered = await GetSettingsPage(server, forgedAccessToken);

            Assert.AreNotEqual(HttpStatusCode.OK, prerendered.StatusCode, "With pre-rendering turned on while the server runs, a forged access_token cookie gets a protected page.");
        }
    }

    private async Task<HttpResponseMessage> GetSettingsPage(AppTestServer server, string? accessToken)
    {
        using var httpClient = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };
        // Under its culture, which answers as it is: the bare url redirects to it whatever the page is.
        using var request = new HttpRequestMessage(HttpMethod.Get, CultureInfoManager.InvariantGlobalization ? PageUrls.Settings : $"/{CultureInfoManager.DefaultCulture.Name}{PageUrls.Settings}");

        if (accessToken is not null)
        {
            request.Headers.Add("Cookie", $"access_token={accessToken}");
        }

        return await httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    /// <summary>A token anyone can write: well-formed, unexpired, and signed by nobody.</summary>
    private static string ForgeAccessToken()
    {
        static string Encode(string json) => Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(json));

        var payload = $$"""{"nameid":"{{Guid.NewGuid()}}","unique_name":"forged","exp":{{DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()}}}""";

        return $"{Encode("""{"alg":"none","typ":"JWT"}""")}.{Encode(payload)}.";
    }
}
