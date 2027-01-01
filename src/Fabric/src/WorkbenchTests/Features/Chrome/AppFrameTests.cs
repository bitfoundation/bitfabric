using Bit.Fabric.Client.Core.Components.Layout;
using Bit.Fabric.Client.Core.Components.Layout.Header;
using Bit.Fabric.LandingPage.Client.Components.Layout;
using Bit.Fabric.LandingPage.Client.Components.Layout.Header;
using Bit.Fabric.Workbench.Components.Preview;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>A page in a view stands in the app's own frame, so what the app's frame looks like is what the view shows.</summary>
[TestClass, TestCategory("UnitTest")]
public class AppFrameTests
{
    [TestMethod]
    [DataRow("settings")]
    [DataRow("theme")]
    public async Task APage_Should_StandInTheAppsOwnFrame(string pageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var view = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<PreviewSurface>(surface => surface.Add(s => s.Page, WorkbenchPageCatalog.Find(pageKey)!)));

        Assert.HasCount(1, view.FindComponents<AppShell>());
        Assert.HasCount(1, view.FindComponents<AppTopBar>());
        Assert.HasCount(1, view.FindComponents<AppMenu>());
    }

    [TestMethod]
    [DataRow("app-home")]
    [DataRow("app-terms")]
    public async Task APageOfTheSite_Should_StandInTheSitesOwnFrame(string pageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var view = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<PreviewSurface>(surface => surface.Add(s => s.Page, WorkbenchPageCatalog.Find(pageKey)!)));

        Assert.HasCount(1, view.FindComponents<LandingTopBar>());
        Assert.HasCount(1, view.FindComponents<LandingNavBar>());
        Assert.IsEmpty(view.FindComponents<AppShell>());
    }
}
