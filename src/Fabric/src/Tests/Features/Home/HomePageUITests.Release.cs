using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;

namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>The stories the pill opens, as the release notes api gives them: a list of their own.</summary>
    private static ReleaseStories Stories => ReleaseStoriesCatalog.Stories;

    /// <summary>The pill's and the stories' title: bit Fabric 11.2 has been released.</summary>
    private static string ReleaseTitle => Stories.Title.En;

    /// <summary>The last story's call to action: Start my project.</summary>
    private static string ReleaseCta => Stories.Cta.Text.En;

    /// <summary>The opening story, then the rest.</summary>
    private static int StoryCount => Stories.Stories.Length + 1;

    /// <summary>
    /// The new project page says bit Fabric 11.2 has been released, and its pill opens the stories from the release notes api, one
    /// at a time and in their own order (bitfabric-internal/specs/getting-started.md, 2026-11-30, and home-page.md, "The
    /// release notes"). "Start my project" waits on the last story, where it only closes them.
    /// </summary>
    [TestMethod]
    public async Task TheNewProjectPage_Should_SayBitFabric11IsOut_AndShowItsHighlights()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.NewProject).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle });
        await Expect(stories).ToBeVisibleAsync();
        await Expect(stories.GetByText($"1 / {StoryCount}")).ToBeVisibleAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = LandingStrings.Back })).ToBeDisabledAsync();
        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = ReleaseCta })).ToHaveCountAsync(0);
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
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();

        var stories = Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle });
        await Expect(stories).ToContainTextAsync(Stories.Stories[0].Title.En);

        await ReadEveryStory(stories);

        await stories.GetByRole(AriaRole.Link, new() { Name = ReleaseCta }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.NewProject}$"));
    }

    /// <summary>
    /// The opening story links every version (bitfabric-internal/specs/home-page.md, "The release notes"), from which the newest
    /// stable version's page shows its highlights by group under one h1, then every version again, from which a prerelease's
    /// page opens with its own highlights and a tag that says it is one.
    /// </summary>
    [TestMethod]
    public async Task AVisitor_Should_ReadAVersionsNotesOnItsOwnPage_FromTheStories()
    {
        var latest = ReleaseNotesCatalog.Latest;

        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = ReleaseTitle }).ClickAsync();
        await Page.GetByRole(AriaRole.Dialog, new() { Name = ReleaseTitle }).GetByRole(AriaRole.Link, new() { Name = LandingStrings.ReleasesEveryVersion }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US{Regex.Escape(LandingRoutes.Releases)}$"));
        await Page.GetByRole(AriaRole.Link, new() { Name = $"bit Fabric {latest.Version}", Exact = true }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US{Regex.Escape(LandingRoutes.Release(latest.Version))}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(string.Format(CultureInfo.InvariantCulture, LandingStrings.ReleasesVersionTitle, latest.Version));
        foreach (var group in latest.Groups)
        {
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = group.Title.En })).ToBeVisibleAsync();
        }
        foreach (var highlight in latest.Highlights)
        {
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = highlight.Title.En })).ToBeVisibleAsync();
        }
        await Expect(Page.Locator(".rl-when").GetByText(LandingStrings.ReleasesPrerelease, new() { Exact = true })).ToHaveCountAsync(0);

        // Every version is listed, this one marked as the page, and a prerelease's page opens from there
        var prerelease = ReleaseNotesCatalog.All.First(notes => notes.IsPrerelease);
        await Expect(Page.Locator("[aria-current='page']").GetByText(latest.Version)).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = $"bit Fabric {prerelease.Version}" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US{Regex.Escape(LandingRoutes.Release(prerelease.Version))}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(string.Format(CultureInfo.InvariantCulture, LandingStrings.ReleasesVersionTitle, prerelease.Version));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 3, Name = prerelease.Highlights.First().Title.En })).ToBeVisibleAsync();
        await Expect(Page.Locator(".rl-when").GetByText(LandingStrings.ReleasesPrerelease, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Next through the opening story and every highlight, to the last one.</summary>
    private async Task ReadEveryStory(ILocator stories)
    {
        for (var page = 2; page <= StoryCount; page++)
        {
            await stories.GetByRole(AriaRole.Button, new() { Name = LandingStrings.NewProjectNext }).ClickAsync();
            await Expect(stories.GetByText($"{page} / {StoryCount}")).ToBeVisibleAsync();
        }

        await Expect(stories.GetByRole(AriaRole.Button, new() { Name = LandingStrings.NewProjectNext })).ToHaveCountAsync(0);
    }
}
