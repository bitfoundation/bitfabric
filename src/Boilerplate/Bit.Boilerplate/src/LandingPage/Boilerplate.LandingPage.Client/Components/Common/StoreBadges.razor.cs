using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class StoreBadges
{
    [AutoInject] private Navigator navigator = default!;

    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    [Parameter] public bool ShowComingSoon { get; set; } = true;

    [Parameter] public string? Campaign { get; set; }

    [Parameter] public string? Class { get; set; }

    private LandingPlatform? visitorPlatform;
    private IReadOnlyList<LandingPlatformLink> shown = [];

    protected override void OnParametersSet()
    {
        shown = Shown();

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            visitorPlatform = LandingPlatforms.FromUserAgent(await navigator.GetUserAgent());

            if (visitorPlatform is not null)
            {
                shown = Shown();
                StateHasChanged();
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    // macOS shares the App Store badge with iOS, so it shows only when there's no iOS link
    private List<LandingPlatformLink> Shown() => [.. Site.Platforms
        .Where(l => l.Status is not LandingPlatformStatus.ComingSoon && l.Url is not null && (l.Platform is not LandingPlatform.macOS || Site.Find(LandingPlatform.iOS) is null))
        .OrderBy(l => l.Platform == visitorPlatform ? 0 : 1)
        .ThenBy(l => l.Platform)];

    private string Track(LandingPlatformLink link)
    {
        if (Campaign is null)
            return link.Url!;

        var separator = link.Url!.Contains('?') ? '&' : '?';

        // Google Play hands referrer on to the installed app, and ct is the App Store's campaign token
        return link.Platform switch
        {
            LandingPlatform.Android => $"{link.Url}{separator}referrer={Uri.EscapeDataString($"utm_source=landing&utm_campaign={Campaign}")}",
            LandingPlatform.iOS or LandingPlatform.macOS => $"{link.Url}{separator}ct={Uri.EscapeDataString(Campaign)}",
            _ => link.Url
        };
    }

    private string PlatformName(LandingPlatform platform) => Localizer[$"Platform{platform}"];
}
