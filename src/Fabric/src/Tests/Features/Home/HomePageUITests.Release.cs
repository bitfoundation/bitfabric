using Bit.Fabric.Server.Shared.Features.ReleaseNotes;

namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>The newest stable version, whose highlights the stories show, as the release notes api gives them.</summary>
    private static VersionNotes Latest => ReleaseNotesCatalog.Latest;

    /// <summary>The pill's and the stories' title: bit Fabric 11 has been released.</summary>
    private static string ReleaseTitle => Latest.Stories!.Title.En;

    /// <summary>The last story's call to action: Start my project.</summary>
    private static string ReleaseCta => Latest.Stories!.Cta.Text.En;

    /// <summary>The opening story, then one a highlight.</summary>
    private static int StoryCount => Latest.Highlights.Count() + 1;

    /// <summary>
    /// The new project page says the newest stable version has been released, and its pill opens the version's highlights from
    /// the release notes api, in plain words, as stories, one at a time, without the license, which the pricing page says
    /// (bitfabric-internal/specs/getting-started.md, 2026-11-30, and home-page.md, "The release notes"). "Start my project"
    /// waits on the last story, where it only closes them.
    /// </summary>
    [TestMethod]
    public async Task TheNewProjectPage_Should_SayBitFabric11IsOut_AndShowItsHighlights()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.NewProject).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        Assert.AreEqual("bit Fabric 11 has been released", ReleaseTitle);
        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle });
        await Expect(stories).ToBeVisibleAsync();
        await Expect(stories.GetByText($"1 / {StoryCount}")).ToBeVisibleAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.Back })).ToBeDisabledAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = ReleaseCta })).ToHaveCountAsync(0);
        foreach (var highlight in Latest.Highlights)
        {
            await Expect(stories).ToContainTextAsync(highlight.Title.En);
        }
        await Expect(stories).Not.ToContainTextAsync(new Regex("license", RegexOptions.IgnoreCase));

        await ReadEveryStory(stories);

        await stories.GetByRole(AriaRole.Button, new() { Name = ReleaseCta }).ClickAsync();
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

        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle });
        await Expect(stories).ToContainTextAsync(Latest.Highlights.First().Title.En);

        await ReadEveryStory(stories);

        await stories.GetByRole(AriaRole.Link, new() { Name = ReleaseCta }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.NewProject}$"));
    }

    /// <summary>
    /// The opening story links the version's own page (bitfabric-internal/specs/home-page.md, "The release notes", 2026-12-01),
    /// which shows its highlights by group under one h1, then every version, from which a prerelease's page opens with its own
    /// highlights and a tag that says it is one.
    /// </summary>
    [TestMethod]
    public async Task AVisitor_Should_ReadAVersionsNotesOnItsOwnPage_FromTheStories()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TourSkip }).ClickAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();
        await Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle }).GetByRole(AriaRole.Link, new() { Name = AppStrings.NewProjectReleasePage }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US{Regex.Escape(PageUrls.Release(Latest.Version))}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(string.Format(CultureInfo.InvariantCulture, AppStrings.ReleasesVersionTitle, Latest.Version));
        foreach (var group in Latest.Groups)
        {
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = group.Title.En })).ToBeVisibleAsync();
        }
        foreach (var highlight in Latest.Highlights)
        {
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = highlight.Title.En })).ToBeVisibleAsync();
        }
        await Expect(Page.Locator(".rl-when").GetByText(AppStrings.ReleasesPrerelease, new() { Exact = true })).ToHaveCountAsync(0);

        // Every version is listed, this one marked as the page, and a prerelease's page opens from there
        var prerelease = ReleaseNotesCatalog.All.First(notes => notes.IsPrerelease);
        await Expect(Page.Locator("[aria-current='page']").GetByText(Latest.Version)).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = $"bit Fabric {prerelease.Version}" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US{Regex.Escape(PageUrls.Release(prerelease.Version))}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(string.Format(CultureInfo.InvariantCulture, AppStrings.ReleasesVersionTitle, prerelease.Version));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = prerelease.Highlights.First().Title.En })).ToBeVisibleAsync();
        await Expect(Page.Locator(".rl-when").GetByText(AppStrings.ReleasesPrerelease, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Next through the opening story and every highlight, to the last one.</summary>
    private async Task ReadEveryStory(ILocator stories)
    {
        for (var page = 2; page <= StoryCount; page++)
        {
            await stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectNext }).ClickAsync();
            await Expect(stories.GetByText($"{page} / {StoryCount}")).ToBeVisibleAsync();
        }

        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = AppStrings.NewProjectNext })).ToHaveCountAsync(0);
    }
}
