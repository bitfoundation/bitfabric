using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Background jobs page with a job open is the app's own page, so its Delete asks first.</summary>
[TestClass, TestCategory("UITest")]
public class BackgroundJobsUITests : WorkbenchPageTest
{
    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task DeletingTheOpenedJob_Should_AskFirst(WorkbenchSurface surface)
    {
        await OpenPreview("background-jobs", "?sw-job=open");

        var panel = Page.GetByRole(AriaRole.Dialog).Filter(new() { HasText = $"#{BackgroundJobsSamples.NewestFailedId}" });
        await WaitUntilAtRest(panel);

        await Press(panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true }));
        await Expect(Page.GetByText(string.Format(AppStrings.BackgroundJobsDeleteOne, BackgroundJobsSamples.NewestFailedId))).ToBeVisibleAsync();
        await Press(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }));

        await Press(panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }));
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(Page).Not.ToHaveURLAsync(new Regex("sw-job|[?&]id="));
    }
}
