namespace Bit.Fabric.Tests.Features.Configuration;

[TestClass, TestCategory("IntegrationTest")]
public partial class ForceUpdateTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AClientWhoseMajorVersionIsBehindTheServers_Should_BeRefused()
    {
        await using var server = new AppTestServer();

        // The app's versions have no major yet, so the server is given one, and the web's minimum is taken away.
        await server.Build(configureTestConfiguration: configuration =>
            {
                configuration["ServerVersion"] = "2.5.1";
                configuration["SupportedAppVersions:MinimumSupportedWebAppVersion"] = null;
            })
            .Start(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, await CallAs(server, "1.9.9"));
        Assert.AreEqual(HttpStatusCode.OK, await CallAs(server, "2.0.0"));
    }

    /// <summary>
    /// 1.0.8 took away the api for a project's own members, which every client up to 1.0.7 calls on a project's Settings
    /// tab, so those are asked to update instead of finding it broken, as the clients up to 0.0.22 were when Teams, Licenses
    /// and Projects reshaped the projects' and monitoring's api.
    /// </summary>
    [TestMethod]
    [DataRow("Web")]
    [DataRow("Windows")]
    public async Task AClientFromBeforeProjectsLostTheirMemberList_Should_BeAskedToUpdate(string platform)
    {
        await using var server = new AppTestServer();

        await server.Build().Start(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, await CallAs(server, "1.0.7", platform));
        Assert.AreEqual(HttpStatusCode.OK, await CallAs(server, "1.0.8", platform));
    }

    [TestMethod]
    public async Task AMinimumVersionSetForThePlatform_Should_WinOverTheMajorVersionRule()
    {
        await using var server = new AppTestServer();

        await server.Build(configureTestConfiguration: configuration => configuration["SupportedAppVersions:MinimumSupportedWebAppVersion"] = "0.5.0")
            .Start(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, await CallAs(server, "0.9.0"));
        Assert.AreEqual(HttpStatusCode.BadRequest, await CallAs(server, "0.4.0"));
    }

    private async Task<HttpStatusCode> CallAs(AppTestServer server, string appVersion, string platform = "Web")
    {
        using var client = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "alive");
        request.Headers.Add("X-App-Version", appVersion);
        request.Headers.Add("X-App-Platform", platform);

        using var response = await client.SendAsync(request, TestContext.CancellationToken);

        return response.StatusCode;
    }
}
