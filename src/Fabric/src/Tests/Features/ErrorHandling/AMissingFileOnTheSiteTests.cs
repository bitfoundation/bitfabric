namespace Bit.Fabric.Tests.Features.ErrorHandling;

[TestClass]
public class AMissingFileOnTheSiteTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AMissingFileOnTheSite_Should_AnswerA404AtItsOwnAddress()
    {
        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.Address };

        foreach (var path in new[] { "/images/nothing-here.png", "/wp-login.php", "/en-US/old-page.html" })
        {
            using var response = await client.GetAsync(path, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{path} is sent to {response.Headers.Location}.");
        }
    }
}
