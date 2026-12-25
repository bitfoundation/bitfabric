using Bit.BevTools;
using Bit.Fabric.Client.Core.Components.Layout.Diagnostic;
using Bit.Fabric.Client.Core.Infrastructure.Services.DiagnosticLog;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;

namespace Bit.Fabric.Tests.Features.Diagnostics;

/// <summary>
/// Nothing of BevTools runs until someone opens it, usually because something went wrong before: it has to show what the app
/// logged until then. Rendered in memory on the app's own client services, so it needs no server and no browser.
/// </summary>
[TestClass]
public class AppBevToolsTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task BevTools_Should_ShowWhatWasLoggedBeforeItOpened()
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });
        var devTools = ctx.Render<AppDevTools>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(new()))));

        Assert.IsEmpty(devTools.Markup.Trim(), "BevTools renders before anyone opened it.");

        var error = $"Broke before BevTools opened {Guid.NewGuid():N}";
        ILogger logger = new DiagnosticLogger(TimeProvider.System) { Category = nameof(AppBevToolsTests) };
        logger.LogError("{Error}", error);

        // What the error page's button asks for (See AppErrorBoundary).
        ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.SHOW_DEV_TOOLS, "timeline severity:error");

        await devTools.WaitForAssertionAsync(() => Assert.Contains(error, devTools.Markup), TimeSpan.FromSeconds(10));
    }

    [TestMethod, TestCategory("FastTest")]
    public void BevTools_Should_HaveBelemetrysSupportPanel()
    {
        var options = new BevToolsOptions();

        AppBevTools.Configure(options);

        Assert.ContainsSingle(options.Extensions.OfType<BevToolsBelemetryExtension>(), "BevTools has no Support panel.");
    }
}
