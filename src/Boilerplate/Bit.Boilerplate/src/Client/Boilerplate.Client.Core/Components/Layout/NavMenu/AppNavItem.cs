namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// A page of the app's menu (See <see cref="AppNavMenu"/>). Wrap it in <c>AuthorizeView</c> to show it only to someone who
/// may open the page; it keeps its place in the menu whenever it shows up.
/// </summary>
public class AppNavItem : AppNavEntry
{
    /// <summary>The page's address as the app's code knows it, a <see cref="PageUrls"/> constant: the menu links to it under the current culture.</summary>
    [Parameter, EditorRequired] public string Url { get; set; } = default!;

    /// <summary>The other addresses that mark the item as the page shown, such as a page that opens from this one.</summary>
    [Parameter] public string[]? AdditionalUrls { get; set; }

    [Parameter] public BitNavMatch? Match { get; set; }

    /// <summary>What the menu shows after the item's name: a badge, a count or a "Soon" mark.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    internal override string Identity => Key ?? Url;

    protected override object State => (base.State, Url, Match, AdditionalUrls is null ? null : string.Join(' ', AdditionalUrls), ChildContent);

    /// <summary>
    /// Every address of the page: the culture-less one the app's own code navigates to, and each culture's, which a full
    /// page load serves it under, so the item is marked whichever the page was opened by.
    /// </summary>
    public string[] GetAddresses()
    {
        string[] urls = [Url, .. AdditionalUrls ?? []];
        return [.. urls, .. urls.SelectMany(CultureInfoManager.GetCultureUrls)];
    }

    /// <summary>
    /// The page under the current culture (<c>/en-US/about</c>), the address a full page load serves it under, so a search
    /// engine that follows the link meets no redirect (See <see cref="CultureInfoManager.GetCurrentCultureUrl"/>).
    /// </summary>
    public string Href => CultureInfoManager.GetCurrentCultureUrl(Url);
}
