using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>An environment's settings (bitfabric-internal/specs/monitoring.md), rendered in memory against stand-ins of the apis.</summary>
[TestClass, TestCategory("UITest")]
public class ProjectSettingsTests
{
    private readonly IMonitoringsController monitorings = A.Fake<IMonitoringsController>();
    private readonly IProjectIncidentsController incidents = A.Fake<IProjectIncidentsController>();

    [TestMethod]
    public async Task ADisconnectedApp_Should_SayNothingOfWhatIsRead()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);

        var connected = Open(ctx, ProjectConnectionStatus.Connected, reads: "https://shop.example/healthz");
        connected.WaitForAssertion(() => Assert.Contains("and nothing else", connected.Markup));

        var disconnected = Open(ctx, ProjectConnectionStatus.Disconnected, reads: null);
        disconnected.WaitForAssertion(() => Assert.Contains("bit Fabric has forgotten its approval", disconnected.Markup));
        Assert.DoesNotContain("and nothing else", disconnected.Markup, "Nothing is read.");
    }

    /// <summary>
    /// The second click of a double click lands where the first did, and the keyboard's place on the page is the button just
    /// pressed: it stays, and the question comes beside it.
    /// </summary>
    [TestMethod]
    [DataRow("Disconnect", "Yes, disconnect Shop")]
    [DataRow("Remove Shop", "Yes, remove Shop")]
    public async Task Confirming_Should_LeaveThePressedButtonInItsPlace(string button, string confirm)
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);

        var cut = Open(ctx, ProjectConnectionStatus.Connected, reads: "https://shop.example/healthz");
        cut.WaitForAssertion(() => Assert.HasCount(1, ButtonsOf(cut, button)));

        await cut.InvokeAsync(() => ButtonsOf(cut, button).Single().Click());
        cut.WaitForAssertion(() => Assert.HasCount(1, ButtonsOf(cut, confirm)));

        Assert.HasCount(1, ButtonsOf(cut, button), "Something else took its place.");
        await cut.InvokeAsync(() => ButtonsOf(cut, button).Single().Click());
        Assert.HasCount(1, ButtonsOf(cut, confirm), "The second click undid or confirmed the first.");
        A.CallTo(() => monitorings.Disconnect(A<Guid>._, A<CancellationToken>._)).MustNotHaveHappened();
        A.CallTo(() => monitorings.Delete(A<Guid>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        return server;
    }

    private BunitContext CreateContext(AppTestServer server) => server.CreateBunitContext(services =>
    {
        services.AddScoped(_ => monitorings);
        services.AddScoped(_ => incidents);
    });

    private IRenderedComponent<ProjectSettings> Open(BunitContext ctx, ProjectConnectionStatus status, string? reads)
    {
        var id = Guid.NewGuid();
        A.CallTo(() => incidents.GetSettings(id, A<CancellationToken>._)).Returns(new ProjectSettingsDto { Id = id, Name = "Shop", Environment = "Production", ApprovedBy = "ada@shop.example", Reads = reads });

        return ctx.Render<ProjectSettings>(parameters => parameters.Add(p => p.Details, new()
        {
            Monitoring = new() { Id = id, ProjectId = id, Name = "Shop", Address = "https://shop.example", ConnectionStatus = status, Health = ProjectHealth.Operational }
        }));
    }

    /// <summary>The buttons of that text to the letter: "Yes, disconnect Shop" isn't "Disconnect".</summary>
    private static AngleSharp.Dom.IElement[] ButtonsOf(IRenderedComponent<ProjectSettings> cut, string text) => [.. cut.FindAll("button").Where(button => button.TextContent.Trim() == text)];

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;
}
