namespace Boilerplate.Tests.Features.OpenApi;

[TestClass]
public class TheApisDescriptionIsKeptTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>Anyone may ask for it, and the server takes a second or more to write it.</summary>
    [TestMethod]
    public async Task TheApisDescription_Should_BeWrittenOnceForAWhile()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        using var visitor = server.CreateRawHttpClient();

        using var first = await visitor.GetAsync("openapi/v1.json", TestContext.CancellationToken);
        first.EnsureSuccessStatusCode();

        using var second = await visitor.GetAsync("openapi/v1.json?anything=else", TestContext.CancellationToken);
        second.EnsureSuccessStatusCode();
        Assert.IsNotNull(second.Headers.Age, "The api's description is written again for every request.");
    }
}
