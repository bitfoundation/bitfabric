using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.WorkbenchTests.Features.Hosting;

[TestClass, TestCategory("IntegrationTest")]
public class WorkbenchHostingTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("styles/workbench.css")]
    [DataRow("scripts/workbench.js")]
    [DataRow("scripts/axe.min.js")]
    [DataRow("Boilerplate.Workbench.styles.css")]
    [DataRow("_content/Boilerplate.Client.Core/styles/app.css")]
    [DataRow("_content/Bit.BlazorUI/styles/bit.blazorui.css")]
    public async Task TheBuiltAssets_Should_BeServed(string url)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        var response = await client.GetAsync(url, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{url} isn't served.");
    }

    [TestMethod]
    public async Task TheWorkbench_Should_RegisterItselfForBitCli()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;

        Assert.HasCount(1, server.Services.GetServices<IHostedService>().OfType<WorkbenchRegistration>());
    }
}
