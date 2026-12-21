namespace Bit.Fabric.Tests.Features.Seo;

// DoNotParallelize: its server runs as Test, and the environment is one for the whole process.
[TestClass, DoNotParallelize]
public class TheLandingPageStaysOutOfSearchOutsideProductionTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Outside Production every response of the landing page keeps search engines away, as the app's do, or test.bitfabric.co
    /// would show up in search results next to bitfabric.co.
    /// </summary>
    [TestMethod]
    public async Task TheLandingPage_Should_StayOutOfSearchOutsideProduction()
    {
        await using var server = new LandingTestServer(environmentName: "Test");
        await server.Build().Start(TestContext.CancellationToken);

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.Address };

        foreach (var path in new[] { "/en-US/", "/robots.txt" })
        {
            using var response = await client.GetAsync(path, TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{path} answered {(int)response.StatusCode}.");
            Assert.AreEqual("noindex, nofollow", string.Join(",", response.Headers.TryGetValues("X-Robots-Tag", out var values) ? values : []), $"{path} is offered to search engines.");
        }
    }
}
