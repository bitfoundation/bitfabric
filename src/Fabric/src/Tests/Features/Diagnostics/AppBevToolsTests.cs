using Bit.BevTools;
using Bit.Fabric.Client.Core.Components.Layout.Diagnostic;

namespace Bit.Fabric.Tests.Features.Diagnostics;

/// <summary>
/// <see cref="AppBevTools.Configure"/> is all the app's own BevTools configuration a BevTools attached on demand gets:
/// in the browser outside Development, where nothing registered BevTools at startup, the loader loads Bit.BevTools and
/// its AdditionalAssemblies, then runs this. The tests run in Development, where BevTools registers at startup, so the
/// configuration is checked here rather than in a browser.
/// </summary>
[TestClass]
public class AppBevToolsTests
{
    [TestMethod, TestCategory("FastTest")]
    public void ABevToolsAttachedOnDemand_Should_HaveBelemetrysSupportPanel()
    {
        var options = new BevToolsOptions();

        AppBevTools.Configure(options);

        Assert.ContainsSingle(options.Extensions.OfType<BevToolsBelemetryExtension>(), "Without it, BevTools opened in a browser outside Development has no Support panel.");
    }
}
