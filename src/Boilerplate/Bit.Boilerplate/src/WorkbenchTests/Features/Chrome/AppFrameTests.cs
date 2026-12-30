using Bunit;
using Boilerplate.Client.Core.Components.Layout;
using Boilerplate.Client.Core.Components.Layout.NavMenu;
using Boilerplate.Workbench.Components.Preview;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>A page in a view stands in the app's own frame, so what the app's frame looks like is what the view shows.</summary>
[TestClass, TestCategory("UnitTest")]
public class AppFrameTests
{
    [TestMethod]
    [DataRow("home")]
    [DataRow("settings")]
    [DataRow("theme")]
    public async Task APage_Should_StandInTheAppsOwnFrame(string pageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var view = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<PreviewSurface>(surface => surface.Add(s => s.Page, WorkbenchPageCatalog.Find(pageKey)!)));

        Assert.HasCount(1, view.FindComponents<AppShell>());
        Assert.HasCount(1, view.FindComponents<AppMainMenu>());
    }
}
