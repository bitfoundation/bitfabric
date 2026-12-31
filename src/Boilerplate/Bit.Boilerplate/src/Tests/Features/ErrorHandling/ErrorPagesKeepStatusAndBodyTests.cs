namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass, TestCategory("UITest"), Retry(2)]
public class ErrorPagesKeepStatusAndBodyTests : AppPageTest
{
    /// <summary>
    /// A broken link answers 404 with the not-found page in it, so crawlers drop it and a visitor without the app running
    /// still reads it; a missing script or stylesheet answers a plain 404, not a page parsed as a script; a page that needs
    /// an account answers 401 with the page that signs the visitor in and brings her back to it, in the language its url
    /// names rather than the one of her cookie or browser. In the browser, a first
    /// visit to a broken link of any depth shows the not-found page, and a signed-out visitor is offered to sign in.
    /// Pre-rendered, like the deployments: with it off the server renders no page to take a body from.
    /// </summary>
    [TestMethod]
    public async Task ErrorPagesKeepStatusAndBody()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(TestContext.CancellationToken);

        using (var httpClient = new HttpClient { BaseAddress = server.WebAppAddress })
        {
            using var notFound = await httpClient.GetAsync("/e2e/route/that-does-not-exist", TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NotFound, notFound.StatusCode, "A broken link answers a status a crawler indexes.");
            Assert.AreEqual(PageUrls.NotFound, PathWithoutCulture(notFound.RequestMessage!.RequestUri!));
            Assert.Contains(AppStrings.NotFoundText, WebUtility.HtmlDecode(await notFound.Content.ReadAsStringAsync(TestContext.CancellationToken)), "A broken link answers an empty 404.");

            using var notAuthorized = await httpClient.GetAsync(PageUrls.Settings, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Unauthorized, notAuthorized.StatusCode, "A page that needs an account is indexed as a 200.");

            var landedOn = notAuthorized.RequestMessage!.RequestUri!;
            Assert.AreEqual(PageUrls.NotAuthorized, PathWithoutCulture(landedOn));
            Assert.Contains($"<title>{AppStrings.NotAuthorizedPageTitle}</title>", WebUtility.HtmlDecode(await notAuthorized.Content.ReadAsStringAsync(TestContext.CancellationToken)), "The 401 carries no page.");

            var query = System.Web.HttpUtility.ParseQueryString(landedOn.Query);
            Assert.AreEqual(PageUrls.Settings, PathWithoutCulture(new Uri(server.WebAppAddress, query["return-url"])), "Signing in from there doesn't come back to the page asked for.");
            Assert.AreEqual("false", query["isForbidden"], "A signed-out visitor is told she isn't allowed, rather than asked to sign in.");

            if (CultureInfoManager.InvariantGlobalization is false)
            {
                using var refusedInPersian = await httpClient.GetAsync($"/fa-IR{PageUrls.Settings}", TestContext.CancellationToken);
                Assert.AreEqual($"/fa-IR{PageUrls.NotAuthorized}", refusedInPersian.RequestMessage!.RequestUri!.AbsolutePath,
                    "A page asked for in Persian sends a signed-out visitor to the not-authorized page in another language, and back to the page in that one.");

                // Without the language cookie the page above left.
                using var firstVisit = new HttpClient { BaseAddress = server.WebAppAddress };
                using var brokenInPersian = await firstVisit.GetAsync("/fa-IR/e2e/route/that-does-not-exist", TestContext.CancellationToken);
                Assert.AreEqual($"/fa-IR{PageUrls.NotFound}", brokenInPersian.RequestMessage!.RequestUri!.AbsolutePath, "A broken Persian link shows the not-found page in another language.");
            }
        }

        using (var noRedirects = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress })
        {
            foreach (var url in new[] { "/_framework/missing-file.js", "/_content/Bit.BlazorUI/missing-file.css" })
            {
                using var response = await noRedirects.GetAsync(url, TestContext.CancellationToken);

                Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, url);
                Assert.IsNull(response.Headers.Location, $"A missing {url} is answered with the not-found page, which the browser parses as a script or a stylesheet.");
            }
        }

        // A first visit, like following a broken link: several segments, which no route matches on the server, and one,
        // which the client router takes for a culture.
        foreach (var path in new[] { "/e2e/route/that-does-not-exist", "/e2e-route-that-does-not-exist" })
        {
            await Page.GotoAsync(new Uri(server.WebAppAddress, path).ToString());

            await Expect(Page.GetByText(AppStrings.NotFoundText, new() { Exact = true })).ToBeVisibleAsync();
        }

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Settings).ToString());

        // The page decides between "sign in" and "not allowed" only once its token refresh has run in the browser.
        await Expect(Page.GetByText(AppStrings.YouAreNotAuthorized, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.Locator("main section").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn })).ToBeVisibleAsync();
    }

    /// <summary>A request naming no culture is redirected to one that does, such as /en-US/not-found.</summary>
    private static string PathWithoutCulture(Uri uri)
    {
        var path = uri.AbsolutePath;

        var culture = CultureInfoManager.SupportedCultures
            .Select(supported => supported.Culture.Name)
            .FirstOrDefault(name => path.StartsWith($"/{name}/", StringComparison.OrdinalIgnoreCase));

        return culture is null ? path : path[(culture.Length + 1)..];
    }
}
