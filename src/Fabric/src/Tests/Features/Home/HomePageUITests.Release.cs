namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>
    /// The new project page says bit Fabric 11 has been released, and its pill opens the release's highlights in plain words,
    /// without the license, which the pricing page says (bitfabric-internal/specs/getting-started.md, 2026-11-30).
    /// </summary>
    [TestMethod]
    public async Task TheNewProjectPage_Should_SayBitFabric11IsOut_AndShowItsHighlights()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.NewProject).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseTitle }).ClickAsync();

        var panel = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.NewProjectReleaseTitle });
        await Expect(panel).ToBeVisibleAsync();
        foreach (var highlight in new[] { AppStrings.NewProjectReleaseWorkbench, AppStrings.NewProjectReleaseUp, AppStrings.NewProjectReleaseBetter })
        {
            await Expect(panel).ToContainTextAsync(highlight);
        }
        await Expect(panel).Not.ToContainTextAsync(new Regex("license", RegexOptions.IgnoreCase));

        await panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectReleaseStart }).ClickAsync();
        await Expect(panel).ToBeHiddenAsync();
    }

    /// <summary>
    /// The home page says it too, with the same pill above its title, and there "Start my project" leads to the new project
    /// page, where it only closes the panel.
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

        var panel = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.NewProjectReleaseTitle });
        await Expect(panel).ToContainTextAsync(AppStrings.NewProjectReleaseWorkbench);

        await panel.GetByRole(AriaRole.Link, new() { Name = AppStrings.NewProjectReleaseStart }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.NewProject}$"));
    }
}
