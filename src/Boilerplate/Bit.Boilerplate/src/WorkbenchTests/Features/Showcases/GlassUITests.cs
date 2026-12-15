namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>
/// The Glass design system on the Theme page, measured against Liquid Glass as Apple's iOS 27 UI kit draws it, with the tint
/// #1276C6: glass only on what floats over the content, the content itself solid.
/// </summary>
[TestClass, TestCategory("UITest")]
public class GlassUITests : ShowcaseUITest
{
    private const string Colors = "element => { const style = getComputedStyle(element); return [style.backgroundColor, style.borderTopColor, style.color].join(' | '); }";

    private const string Material = "element => { const style = getComputedStyle(element); return `${style.backgroundColor} | ${style.backdropFilter.startsWith('blur(') ? 'blurred' : style.backdropFilter}`; }";

    private ILocator StateOf(string component, string state) => Page.Locator(".component")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = component, Level = 3, Exact = true }) })
        .Locator(".state").Filter(new() { Has = Page.GetByText(state, new() { Exact = true }) });

    private Task OpenTheThemePage(string section, string theme, string? accent = null)
        => OpenPreview("theme", $"?sw-section={section}&design=glass&theme={theme}{(accent is null ? null : $"&accent={accent}")}");

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task TheTabBar_Should_FloatAsGlassOverTheContent(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var bar = Page.Locator(".app-bottom-bar .glass-tab-bar");

        // A 62px capsule 21px from the screen's sides, in Small glass.
        Assert.AreEqual("62 | 21 | 21 | capsule",
                        await bar.EvaluateAsync<string>("bar => { const box = bar.getBoundingClientRect(); return `${Math.round(box.height)} | ${Math.round(box.left)} | ${Math.round(innerWidth - box.right)} | ${parseFloat(getComputedStyle(bar).borderTopLeftRadius) >= box.height / 2 ? 'capsule' : 'square'}`; }"));
        Assert.AreEqual("rgba(241, 241, 241, 0.55) | blurred", await bar.EvaluateAsync<string>(Material));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ACard_Should_StaySolid(WorkbenchSurface surface)
    {
        await OpenTheThemePage("surfaces", "light");

        var card = StateOf("BitCard", WorkbenchStrings.ThemeSurfacesTitleBodyAndActions).Locator(".state-sample > *").First;

        // The secondary grouped background, with no blur and no shadow, on the grouped page.
        Assert.AreEqual("rgb(255, 255, 255) | none", await card.EvaluateAsync<string>(Material));
        Assert.AreEqual("none", await card.EvaluateAsync<string>("card => getComputedStyle(card).boxShadow"));
        Assert.AreEqual("rgb(242, 242, 247)", await Page.Locator("body").EvaluateAsync<string>("body => getComputedStyle(body).backgroundColor"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnAccentPickInDark_Should_BringItsOwnTint(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "dark", "6750a4");

        var fill = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);
        var text = StateOf($"BitButton · {BitVariant.Text}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        // #6750A4's prominent fill under a white label, and its lighter dark tint on a borderless button.
        await WorkbenchTestReviewer.WaitFor(() => fill.EvaluateAsync<string>(Colors),
                                            colors => colors is "rgb(112, 90, 174) | rgba(0, 0, 0, 0) | rgb(255, 255, 255)");
        Assert.AreEqual("rgba(0, 0, 0, 0) | rgba(0, 0, 0, 0) | rgb(150, 129, 215)", await text.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheControls_Should_BeCapsules(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        Assert.AreEqual("capsule | rgb(18, 118, 198)",
                        await button.EvaluateAsync<string>("button => { const style = getComputedStyle(button); return `${parseFloat(style.borderTopLeftRadius) >= button.getBoundingClientRect().height / 2 ? 'capsule' : style.borderTopLeftRadius} | ${style.backgroundColor}`; }"));

        // Its touch target is 44px however small the box (the target reaches out from inside the border).
        Assert.AreEqual(44, await button.EvaluateAsync<int>("button => Math.round(button.clientHeight - 2 * parseFloat(getComputedStyle(button, '::after').top))"));

        await OpenTheThemePage("inputs", "light");

        // The switch's knob is a 38x24 capsule, not a circle.
        var knob = Page.Locator(".glass-switch-knob").First;
        Assert.AreEqual("38 | 24 | capsule",
                        await knob.EvaluateAsync<string>("knob => { const box = knob.getBoundingClientRect(); return `${Math.round(box.width)} | ${Math.round(box.height)} | ${parseFloat(getComputedStyle(knob).borderTopLeftRadius) >= box.height / 2 ? 'capsule' : 'square'}`; }"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task ReduceTransparency_Should_MakeTheGlassOpaque(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        // What the iOS and macOS app sets when the device asks for less transparency, which WebKit's CSS can't read.
        await Page.EvaluateAsync("() => document.documentElement.setAttribute('data-reduce-transparency', '')");

        Assert.AreEqual("rgb(255, 255, 255) | none", await Page.Locator(".app-bottom-bar .glass-tab-bar").EvaluateAsync<string>(Material));
    }
}
