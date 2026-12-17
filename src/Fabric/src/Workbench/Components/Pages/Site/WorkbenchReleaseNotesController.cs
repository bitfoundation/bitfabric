using Bit.Fabric.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;
using Bit.Fabric.Workbench.Infrastructure.Services.StandIns;

namespace Bit.Fabric.Workbench.Components.Pages.Site;

/// <summary>
/// Stands in for bit Fabric's release notes api, which the home page's and the new project page's stories read: a sample
/// version and sample stories, with a few highlights in English and Persian, through the view's data state. The real notes
/// and stories are the server's (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
public sealed class WorkbenchReleaseNotesController(WorkbenchScenarioState scenarioState) : WorkbenchStandIn(scenarioState, "release-notes"), IReleaseNotesController
{
    private static readonly ReleaseVersionDto sampleVersion = new() { Version = "11.0.0", ReleasedOn = new(2026, 12, 1) };

    public Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken)
        => Load("versions", () => new[] { sampleVersion }, () => [], cancellationToken);

    public Task<ReleaseNotesDto> GetNotes(string version, string? language, CancellationToken cancellationToken)
        => version == sampleVersion.Version ? Load("notes", () => Sample(language), () => Sample(language), cancellationToken) : throw new ResourceNotFoundException();

    public Task<ReleaseStoriesDto> GetStories(string? language, CancellationToken cancellationToken)
        => Load("stories", () => SampleStories(language), () => SampleStories(language), cancellationToken);

    /// <summary>No page the Workbench shows reads the package caps, which only bit outdated asks for.</summary>
    public Task<PackageCapsDto> GetPackageCaps(string version, CancellationToken cancellationToken)
        => throw new ResourceNotFoundException();

    private static ReleaseNotesDto Sample(string? language)
    {
        var fa = language?.StartsWith("fa", StringComparison.OrdinalIgnoreCase) is true;

        ReleaseHighlightDto Highlight(string icon, string title, string text, string faTitle, string faText)
            => new() { Icon = icon, Title = fa ? faTitle : title, Text = fa ? faText : text };

        return new()
        {
            Version = sampleVersion.Version,
            ReleasedOn = sampleVersion.ReleasedOn,
            Language = fa ? "fa" : "en",
            Highlights = "",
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
        var notes = Sample(language);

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
