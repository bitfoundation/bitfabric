using Bit.Fabric.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

/// <summary>
/// Says the newest stable version of bit Fabric has been released, as a small pill with only its title until a click opens its
/// highlights as stories, one at a time, a visitor who isn't a developer understands and gains from
/// (bitfabric-internal/specs/getting-started.md and home-page.md). Its title, opening line, highlights with their icons and call to
/// action come from the release notes api, so they look the same whichever version they show; the version's own page shows the
/// highlights too, and the stories link it. The prerendered page carries the title, the link and the
/// highlights in a hidden section, so crawlers and the page's copy read them. Without its notes, the pill stays away.
/// </summary>
public partial class AppReleaseNews
{
    /// <summary>A page of the stories: the opening one has no highlight.</summary>
    private sealed record Story(string Group, ReleaseHighlightDto? Highlight);

    [AutoInject] private IReleaseNotesController releaseNotesController = default!;

    private ReleaseNotesDto? notes;

    /// <summary>The notes' frame of the stories: their title, the opening line and the last story's call to action.</summary>
    private ReleaseStoriesDto Frame => notes!.Stories!;

    private Story[] stories = [];

    private bool isOpen;

    private BitCarousel? carousel;

    private int storyPage = 1;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        try
        {
            var latest = await releaseNotesController.GetLatest(CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);
            notes = latest.Stories is null ? null : latest;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            // News, not the page: the pill stays away, and the failure is only logged
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }

        if (notes is null)
            return;

        stories =
        [
            new(Localizer[nameof(AppStrings.NewProjectReleaseNew)], null),
            .. notes.Groups.SelectMany(group => group.Highlights.Select(highlight => new Story(group.Title, highlight)))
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

    /// <summary>The major version, as the stories' badge and their opening story's large number show it: bit Fabric 11.</summary>
    private string Major => notes!.Version.Split('.')[0];

    /// <summary>The version's own page, in the page's culture.</summary>
    private string PageUrl => CultureInfoManager.GetCurrentCultureUrl(PageUrls.Release(notes!.Version));

    /// <summary>
    /// Where the last story's call to action leads, such as the new project page, in the page's culture. Null on that page
    /// itself, where it only closes the stories, so the wizard keeps where the visitor is.
    /// </summary>
    private string? CtaUrl => string.Equals(new Uri(new Uri(NavigationManager.Uri).GetUrlWithoutCulture()).AbsolutePath.TrimEnd('/'), Frame.CtaUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
        ? null
        : CultureInfoManager.GetCurrentCultureUrl(Frame.CtaUrl);

    private static string ArrowIcon => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitIconName.ChevronLeft : BitIconName.ChevronRight;
}
