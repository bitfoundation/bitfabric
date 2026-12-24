using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.ErrorHandling;

/// <summary>
/// The layout waits for the api while it prerenders a signed-in user's page. A not-found page streamed meanwhile would end
/// halfway, so it is sent once it is whole.
/// </summary>
[TestClass]
public class ASignedInUsersNotFoundPageComesWholeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ASignedInUsersNotFoundPageComesWhole()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            // The server prerenders as the signed-in user on WebAssembly only.
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        // The cookie is sent by hand, as the browser of the user sends it.
        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { UseCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server.WebAppAddress, $"/en-US{PageUrls.NotFound}"));
        request.Headers.Add("Cookie", $"access_token={accessToken}");

        using var response = await httpClient.SendAsync(request, cancellationToken);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("</html>", await response.Content.ReadAsStringAsync(cancellationToken));
    }
}
