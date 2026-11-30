namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>
    /// The new project page says bit Fabric 11 has been released, and its pill opens the release's highlights in plain words,
    /// as stories, one at a time, without the license, which the pricing page says (bitfabric-internal/specs/getting-started.md,
    /// 2026-11-30). "Start my project" waits on the last story, where it only closes them.
    /// </summary>
    [TestMethod]
    public async Task TheNewProjectPage_Should_SayBitFabric11IsOut_AndShowItsHighlights()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.NewProject).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.NewProjectReleaseTitle });
        await Expect(stories).ToBeVisibleAsync();
        await Expect(stories.GetByText("1 / 13")).ToBeVisibleAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.Back })).ToBeDisabledAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseStart })).ToHaveCountAsync(0);
        foreach (var highlight in new[] { AppStrings.NewProjectReleaseWorkbench, AppStrings.NewProjectReleaseUp, AppStrings.NewProjectReleaseBetter })
        {
            await Expect(stories).ToContainTextAsync(highlight);
        }
        await Expect(stories).Not.ToContainTextAsync(new Regex("license", RegexOptions.IgnoreCase));

        await ReadEveryStory(stories);

        await stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseStart }).ClickAsync();
        await Expect(stories).ToBeHiddenAsync();
    }

    /// <summary>
    /// The home page says it too, with the same pill above its title, and there "Start my project", on the last story, leads to
    /// the new project page.
    /// </summary>
    [TestMethod]
    public async Task TheHomePage_Should_SayBitFabric11IsOut_AndLeadToANewProject()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TourSkip }).ClickAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.NewProjectReleaseTitle });
        await Expect(stories).ToContainTextAsync(AppStrings.NewProjectReleaseWorkbench);

        await ReadEveryStory(stories);

        await stories.GetByRole(AriaRole.Link, new() { Name = AppStrings.NewProjectReleaseStart }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.NewProject}$"));
    }

    /// <summary>Next through the opening story and the twelve highlights, to the last one.</summary>
    private async Task ReadEveryStory(ILocator stories)
    {
        for (var page = 2; page <= 13; page++)
        {
            await stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectNext }).ClickAsync();
            await Expect(stories.GetByText($"{page} / 13")).ToBeVisibleAsync();
        }

        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectNext })).ToHaveCountAsync(0);
    }
}
