using Bit.Fabric.Server.Web.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// A page the server or the CDN keeps goes to every visitor, so it is rendered for a visitor: the page and the cache take
/// the user from the same place, the request's sign-in.
/// </summary>
[TestClass]
public class KeptPagesAreRenderedForAVisitorTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(true, DisplayName = "The web app reads the api's signing keys")]
    [DataRow(false, DisplayName = "The web app can't reach the api's signing keys")]
    public async Task KeptPagesAreRenderedForAVisitor(bool readsTheApisKeys)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.FakeExternalStatistics(), configureTestWebAppServices: services =>
        {
            // The pages read the token as deployed ones do, and the client below keeps its own in memory.
            services.AddTransient<IAuthTokenProvider>(sp => sp.GetRequiredService<IHttpContextAccessor>().HttpContext is null
                ? ActivatorUtilities.CreateInstance<TestAuthTokenProvider>(sp)
                : ActivatorUtilities.CreateInstance<ServerSideAuthTokenProvider>(sp));

            if (readsTheApisKeys is false)
            {
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => options.MetadataAddress = "http://127.0.0.1:1/");
            }
        }, configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var token = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        using var httpClient = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server.WebAppAddress };

        var (visitorsPage, visitorsPageIsKept) = await Get(cookie: null, authorization: null);
        Assert.IsTrue(visitorsPageIsKept, "The page under test is one every visitor gets.");
        Assert.DoesNotContain(email, visitorsPage);

        var (signedInPage, signedInPageIsKept) = await Get(cookie: token, authorization: null);
        Assert.AreEqual(readsTheApisKeys, signedInPage.Contains(email, StringComparison.Ordinal), "Whether the page is rendered for the signed-in user.");
        Assert.AreEqual(readsTheApisKeys is false, signedInPageIsKept, "Whether the page is kept.");

        // The header comes before the cookie, so nobody is signed in on this request.
        var (page, pageIsKept) = await Get(cookie: token, authorization: "Bearer x");
        Assert.IsTrue(pageIsKept);
        Assert.DoesNotContain(email, page, "The kept page is rendered for the cookie's user.");

        async Task<(string Html, bool IsKept)> Get(string? cookie, string? authorization)
        {
            var culture = CultureInfoManager.InvariantGlobalization ? "" : $"/{CultureInfoManager.DefaultCulture.Name}";
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{culture}{PageUrls.About}?caller={Guid.NewGuid()}"); // An address no cache has a page for yet.

            if (cookie is not null)
            {
                request.Headers.Add("Cookie", $"access_token={cookie}");
            }

            if (authorization is not null)
            {
                request.Headers.Add("Authorization", authorization);
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);

            return (await response.Content.ReadAsStringAsync(cancellationToken), response.Headers.CacheControl?.Public is true);
        }
    }
}
