namespace Bit.Fabric.Client.Core.Components.Common;

public partial class AppSharePreview
{
    /// <summary>
    /// bit Fabric's card, 1200 by 630 as Open Graph asks: its mark, its tagline and the five platforms. Server.Web serves it,
    /// so neither the offline cache nor the native apps carry it. Its version changes with the picture, as networks keep a
    /// preview by its address.
    /// </summary>
    private const string DefaultCard = "images/og/bit-fabric.png?v=1";

    [AutoInject] private NavigationManager navigationManager = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public string Description { get; set; } = default!;

    /// <summary>
    /// A page's own card instead of bit Fabric's: the same size, served by Server.Web from <c>images/og</c>, with its version
    /// in the address too.
    /// </summary>
    [Parameter] public string? Card { get; set; }

    /// <summary>What the page's own card shows, for those who can't see it.</summary>
    [Parameter] public string? CardAlt { get; set; }

    /// <summary>The site the page belongs to, in place of bit Fabric, on a page a team serves on its own host name.</summary>
    [Parameter] public string? SiteName { get; set; }

    /// <summary>A square logo, absolute, shown as a small preview in place of any card, on a page a team serves on its own host name.</summary>
    [Parameter] public string? Logo { get; set; }

    /// <summary>Absolute, as the networks read it: the page's own canonical url, culture kept, query dropped.</summary>
    private string Url => new Uri(navigationManager.Uri).GetCanonicalUrl();

    private string Image => Logo ?? new Uri(new Uri(navigationManager.BaseUri), Card ?? DefaultCard).ToString();

    private string ImageAlt => Logo is not null ? SiteName ?? Title : Card is null ? localizer[nameof(AppStrings.AppSharePreviewImageAlt)] : CardAlt ?? Title;

    /// <summary>Open Graph writes a locale with an underscore: fa_IR, en_US.</summary>
    private static string OpenGraphLocale(CultureInfo culture) => culture.Name.Replace('-', '_');
}
