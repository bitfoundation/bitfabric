using Bit.Fabric.LandingPage.Client.Infrastructure.Api;
using Bit.Fabric.Workbench.Infrastructure.Services.StandIns;

namespace Bit.Fabric.Workbench.Components.Pages.Site;

/// <summary>
/// Stands in for bit Fabric's release notes api, which the home page's and the new project page's stories and the releases
/// page read: two sample versions, a release and a prerelease, and sample stories, with a few highlights in English and
/// Persian, through the view's data state. The real notes and stories are the server's
/// (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
public sealed class WorkbenchReleaseNotesController(WorkbenchScenarioState scenarioState) : WorkbenchStandIn(scenarioState, "release-notes"), IReleaseNotesClient
{
    public static readonly ReleaseVersionDto Prerelease = new() { Version = "11.3.0-pre-01", ReleasedOn = new(2026, 12, 21), IsPrerelease = true };

    public static readonly ReleaseVersionDto Release = new() { Version = "11.2.0", ReleasedOn = new(2026, 12, 18) };

    /// <summary>Newest first, as the server lists them, and as many as the site has.</summary>
    public static readonly ReleaseVersionDto[] Versions =
    [
        Prerelease,
        Release,
        .. Enumerable.Range(1, 10).Select(i => new ReleaseVersionDto { Version = $"10.{10 - i}.0", ReleasedOn = Release.ReleasedOn.AddDays(-21 * i), IsPrerelease = i % 5 is 0 })
    ];

    public Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken)
        => Load("versions", () => Versions, () => [], cancellationToken);

    public Task<ReleaseNotesDto?> GetNotes(string version, string? language, CancellationToken cancellationToken)
        => Versions.FirstOrDefault(sample => sample.Version == version) is { } found
            ? Load<ReleaseNotesDto?>("notes", () => Sample(found, language), () => Sample(found, language), cancellationToken)
            : Task.FromResult<ReleaseNotesDto?>(null);

    public Task<ReleaseStoriesDto?> GetStories(string? language, CancellationToken cancellationToken)
        => Load<ReleaseStoriesDto?>("stories", () => SampleStories(language), () => null, cancellationToken);

    private static ReleaseNotesDto Sample(ReleaseVersionDto version, string? language)
    {
        var fa = language?.StartsWith("fa", StringComparison.OrdinalIgnoreCase) is true;

        ReleaseHighlightDto Highlight(string icon, string title, string text, string faTitle, string faText)
            => new() { Icon = icon, Title = fa ? faTitle : title, Text = fa ? faText : text };

        return new()
        {
            Version = version.Version,
            ReleasedOn = version.ReleasedOn,
            IsPrerelease = version.IsPrerelease,
            Language = fa ? "fa" : "en",
            Groups =
            [
                new()
                {
                    Title = fa ? "شروع و ساختن" : "Starting and building",
                    Highlights =
                    [
                        Highlight(BitIconName.Devices3, "See every page before it's built", "Your project's Workbench shows every page of your app on phones, tablets and desktops, with sample data.",
                                  "هر صفحه را پیش از ساخته شدن ببینید", "Workbench پروژهٔ شما هر صفحهٔ اپ را روی گوشی، تبلت و دسکتاپ نشان می‌دهد، با دادهٔ نمونه."),
                        Highlight(BitIconName.TaskList, "Your AI keeps you posted", "Follow its long tasks on the Progress page and answer its questions with a click or by voice.",
                                  "AI شما در جریانتان نگه می‌دارد", "کارهای بلندش را در صفحهٔ Progress دنبال کنید و به سؤال‌هایش با یک کلیک یا با صدای خودتان جواب دهید.")
                    ]
                },
                new()
                {
                    Title = fa ? "انتشار و سالم ماندن" : "Going live and staying healthy",
                    Highlights =
                    [
                        Highlight(BitIconName.Health, "Always up, and you hear it first", "bit Fabric checks every part of your live app every minute and tells you first.",
                                  "همیشه بالا، و شما اول باخبر می‌شوید", "bit Fabric هر دقیقه همهٔ بخش‌های اپ live شما را بررسی می‌کند و اول به خود شما خبر می‌دهد.")
                    ]
                }
            ]
        };
    }

    /// <summary>The sample version's highlights, in order, as the stories show them.</summary>
    private static ReleaseStoriesDto SampleStories(string? language)
    {
        var fa = language?.StartsWith("fa", StringComparison.OrdinalIgnoreCase) is true;
        var notes = Sample(Release, language);

        return new()
        {
            Major = 11,
            Language = notes.Language,
            Title = fa ? "bit Fabric 11.2 منتشر شد" : "bit Fabric 11.2 has been released",
            Lead = fa ? "مهم‌ترین چیزهایی که bit Fabric 11 برایتان دارد، به‌طور خلاصه." : "The most important things bit Fabric 11 brings you, in short.",
            CtaText = fa ? "پروژه‌ام را شروع کنم" : "Start my project",
            CtaUrl = PageUrls.NewProject,
            Stories = [.. notes.Groups.SelectMany(group => group.Highlights.Select(highlight => new ReleaseStoryDto
            {
                Group = group.Title,
                Icon = highlight.Icon,
                Title = highlight.Title,
                Text = highlight.Text
            }))]
        };
    }
}
