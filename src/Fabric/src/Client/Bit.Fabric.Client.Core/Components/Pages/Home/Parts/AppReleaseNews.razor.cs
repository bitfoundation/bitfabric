using Bit.Fabric.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

/// <summary>
/// Says what is new in bit Fabric's major version, as a small pill with only its title until a click opens its most important
/// things as stories, one at a time, a visitor who isn't a developer understands and gains from
/// (bitfabric-internal/specs/getting-started.md and home-page.md). Its title, opening line, stories with their icons and call
/// to action come from the release notes api's own list of them; the opening story links every version's notes. The
/// prerendered page carries the title, the link and the stories in a hidden section, so crawlers and the page's copy read
/// them. Without the stories, the pill stays away.
/// </summary>
public partial class AppReleaseNews
{
    /// <summary>A page of the stories: the opening one has no highlight.</summary>
    private sealed record Story(string Group, ReleaseHighlightDto? Highlight);

    [AutoInject] private IReleaseNotesController releaseNotesController = default!;

    /// <summary>The stories with their title, the opening line and the last story's call to action.</summary>
    private ReleaseStoriesDto? frame;

    private Story[] stories = [];

    private bool isOpen;

    private BitCarousel? carousel;

    private int storyPage = 1;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        try
        {
            frame = await releaseNotesController.GetStories(CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            // News, not the page: the pill stays away, and the failure is only logged
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }

        if (frame is null)
            return;

        stories =
        [
            new(Localizer[nameof(AppStrings.NewProjectReleaseNew)], null),
            .. frame.Stories.Select(story => new Story(story.Group, story))
        ];
    }

    private void Open()
    {
        storyPage = 1;
        isOpen = true;
    }

    private void Close() => isOpen = false;

    private async Task StoryNext() => await carousel!.GoNext();

    private async Task StoryBack() => await carousel!.GoPrev();

    /// <summary>Every version's notes, in the page's culture.</summary>
    private static string ReleasesUrl => CultureInfoManager.GetCurrentCultureUrl(PageUrls.Releases);

    /// <summary>
    /// Where the last story's call to action leads, such as the new project page, in the page's culture. Null on that page
    /// itself, where it only closes the stories, so the wizard keeps where the visitor is.
    /// </summary>
    private string? CtaUrl => string.Equals(new Uri(new Uri(NavigationManager.Uri).GetUrlWithoutCulture()).AbsolutePath.TrimEnd('/'), frame!.CtaUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
        ? null
        : CultureInfoManager.GetCurrentCultureUrl(frame.CtaUrl);

    private static string ArrowIcon => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitIconName.ChevronLeft : BitIconName.ChevronRight;
}
