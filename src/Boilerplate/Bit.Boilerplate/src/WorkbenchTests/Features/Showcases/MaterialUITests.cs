namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>
/// The Material design system on the Theme page, measured against Material 3 Expressive as Compose Material3 draws it, with the
/// color roles of Material Color Utilities' tonal spot scheme of the seed #1276C6.
/// </summary>
[TestClass, TestCategory("UITest")]
public class MaterialUITests : ShowcaseUITest
{
    private const string Colors = "element => { const style = getComputedStyle(element); return [style.backgroundColor, style.borderTopColor, style.color].join(' | '); }";

    private ILocator StateOf(string component, string state) => Page.Locator(".component")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = component, Level = 3, Exact = true }) })
        .Locator(".state").Filter(new() { Has = Page.GetByText(state, new() { Exact = true }) });

    private Task OpenTheThemePage(string section, string theme, string? accent = null, string query = "")
        => OpenPreview("theme", $"?sw-section={section}&design=material&theme={theme}{(accent is null ? null : $"&accent={accent}")}{query}");

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheColorRoles_Should_BeTheSeedsTonalSpotScheme(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        // primary and on-primary on the surface.
        Assert.AreEqual("rgb(55, 97, 142) | rgb(55, 97, 142) | rgb(255, 255, 255)", await button.EvaluateAsync<string>(Colors));
        Assert.AreEqual("rgb(248, 249, 255)", await Page.Locator("body").EvaluateAsync<string>("body => getComputedStyle(body).backgroundColor"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnAccentPickInDark_Should_BringItsOwnTonalSpotScheme(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "dark", "6750a4");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        // The dark primary and on-primary of #6750A4, over the accent switcher's own palette, and the surface it tints.
        await WorkbenchTestReviewer.WaitFor(() => button.EvaluateAsync<string>(Colors),
                                            colors => colors is "rgb(207, 189, 254) | rgb(207, 189, 254) | rgb(54, 39, 93)");
        Assert.AreEqual("rgb(20, 18, 24)", await Page.Locator("body").EvaluateAsync<string>("body => getComputedStyle(body).backgroundColor"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AButton_Should_BeAFortyPixelPillThatTightensItsCornersWhenPressed(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        const string Shape = "button => { const style = getComputedStyle(button); const height = Math.round(button.getBoundingClientRect().height); return `${height} | ${style.paddingInlineStart} | ${parseFloat(style.borderTopLeftRadius) >= height / 2 ? 'pill' : style.borderTopLeftRadius}`; }";

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);
        Assert.AreEqual("40 | 16px | pill", await button.EvaluateAsync<string>(Shape));

        var pressed = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStatePressed).GetByRole(AriaRole.Button);
        await WorkbenchTestReviewer.WaitFor(() => pressed.EvaluateAsync<string>("button => getComputedStyle(button).borderTopLeftRadius"), radius => radius is "8px");
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnOutlineButton_Should_BeNeutral(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Outline}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        // outline-variant around on-surface-variant.
        Assert.AreEqual("rgba(0, 0, 0, 0) | rgb(195, 198, 207) | rgb(67, 71, 78)", await button.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AFocusedTextField_Should_FloatItsLabelOverAPrimaryOutline(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        var input = StateOf("BitTextField", WorkbenchStrings.ThemeStatePlaceholder).GetByRole(AriaRole.Textbox);
        var box = input.Locator("xpath=ancestor::*[contains(concat(' ', @class, ' '), ' m3-field-box ')][1]");
        var label = input.Locator("xpath=ancestor::*[contains(concat(' ', @class, ' '), ' m3-field-wrapper ')][1]/*[contains(concat(' ', @class, ' '), ' m3-field-label ')]");

        const string Outline = "box => { const style = getComputedStyle(box); return `${Math.round(box.getBoundingClientRect().height)} | ${style.borderTopColor} | ${style.boxShadow}`; }";
        const string Label = "label => { const style = getComputedStyle(label); return `${style.top} | ${style.fontSize} | ${style.color}`; }";

        // A 56px box in outline, with the label resting inside it in on-surface-variant.
        Assert.AreEqual("56 | rgb(115, 119, 127) | none", await box.EvaluateAsync<string>(Outline));
        Assert.AreEqual("28px | 16px | rgb(67, 71, 78)", await label.EvaluateAsync<string>(Label));

        await input.FocusAsync();

        // Focused, the outline turns 2px primary inside the box and the label floats onto it.
        await WorkbenchTestReviewer.WaitFor(() => box.EvaluateAsync<string>(Outline), outline => outline is "56 | rgb(55, 97, 142) | rgb(55, 97, 142) 0px 0px 0px 1px inset");
        await WorkbenchTestReviewer.WaitFor(() => label.EvaluateAsync<string>(Label), floated => floated is "0px | 12px | rgb(55, 97, 142)");
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheSelectedNavigationItems_Should_SitOnSecondaryContainerPills(WorkbenchSurface surface)
    {
        await OpenTheThemePage("navs", "light");

        // The navigation bar's 56x32 pill behind the icon.
        var pill = StateOf("BitNavBar", WorkbenchStrings.ThemeStateDefault).Locator(".m3-navbar-selected .m3-navbar-icon");
        Assert.AreEqual("56 | 32 | rgb(215, 227, 248)",
                        await pill.EvaluateAsync<string>("pill => { const box = pill.getBoundingClientRect(); return `${Math.round(box.width)} | ${Math.round(box.height)} | ${getComputedStyle(pill).backgroundColor}`; }"));

        // The drawer's item is a full pill, in on-secondary-container.
        var item = Page.Locator(".m3-nav-selected").First;
        Assert.AreEqual("rgb(215, 227, 248) | rgb(60, 72, 88) | pill",
                        await item.EvaluateAsync<string>("item => { const style = getComputedStyle(item); return `${style.backgroundColor} | ${style.color} | ${parseFloat(style.borderTopLeftRadius) >= item.getBoundingClientRect().height / 2 ? 'pill' : style.borderTopLeftRadius}`; }"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APress_Should_SpreadARippleUntilReleased(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Outline}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);
        // Off its center, where the wave starts and then moves to the middle as it grows.
        await button.HoverAsync(new() { Position = new() { X = 8, Y = 8 } });
        await Page.Mouse.DownAsync();

        await Expect(button.Locator(".m3-ripple-wave")).ToHaveCountAsync(1);

        await Page.Mouse.UpAsync();

        await Expect(button.Locator(".m3-ripple-surface")).ToHaveCountAsync(0);
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APressWithReducedMotion_Should_SpreadNoRippleNorSlideTheLabel(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light", query: "&motion=reduce");

        var button = StateOf($"BitButton · {BitVariant.Outline}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);
        await button.HoverAsync(new() { Position = new() { X = 8, Y = 8 } });
        await Page.Mouse.DownAsync();
        await Page.WaitForTimeoutAsync(100);

        Assert.AreEqual(0, await button.Locator(".m3-ripple-wave").CountAsync());

        await Page.Mouse.UpAsync();

        // The springs follow bit's motion factor, so a device that asks for less motion gets them too.
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await OpenTheThemePage("inputs", "light");

        Assert.AreEqual("1e-05s", await Page.Locator(".m3-field-label").First.EvaluateAsync<string>("label => getComputedStyle(label).transitionDuration.split(', ')[0]"));
    }
}
