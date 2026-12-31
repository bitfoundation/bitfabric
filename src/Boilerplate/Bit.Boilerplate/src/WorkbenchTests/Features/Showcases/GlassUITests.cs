//+:cnd:noEmit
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

    private const string Spokes = "spinner => { const style = getComputedStyle(spinner); return `${style.maskImage.startsWith('url(\"data:image/svg+xml') ? 'spokes' : style.maskImage} | ${style.animationTimingFunction} | ${style.backgroundColor}`; }";

    private const string HeightAndColors = "button => { const style = getComputedStyle(button); return `${Math.round(button.getBoundingClientRect().height)} | ${style.backgroundColor} | ${style.color}`; }";

    /// <summary>How far a color stands from the nearest surface it is drawn on, 3 being the least for what isn't text.</summary>
    private const string ContrastWithItsSurface = """
        (element, color) => {
            const context = new OffscreenCanvas(1, 1).getContext('2d'), root = getComputedStyle(document.documentElement);
            const luminance = (...colors) => {
                for (const layer of colors) { context.fillStyle = layer; context.fillRect(0, 0, 1, 1); }
                const [r, g, b] = [...context.getImageData(0, 0, 1, 1).data].map(value => (value /= 255) <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4);
                return 0.2126 * r + 0.7152 * g + 0.0722 * b;
            };
            const drawn = color.startsWith('--') ? root.getPropertyValue(color) : getComputedStyle(element)[color];
            return Math.min(...['--glass-bg', '--glass-bg-2'].map(surface => {
                const [low, high] = [luminance(root.getPropertyValue(surface)), luminance(root.getPropertyValue(surface), drawn)].sort((a, b) => a - b);
                return (high + 0.05) / (low + 0.05);
            }));
        }
        """;

    private ILocator StateOf(string component, string state) => Page.Locator(".component")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = component, Level = 3, Exact = true }) })
        .Locator(".state").Filter(new() { Has = Page.GetByText(state, new() { Exact = true }) });

    private async Task OpenTheThemePage(string section, string theme, string? accent = null, string query = "")
    {
        // The computer the tests run on may ask for less transparency itself, which the glass would follow.
        var devTools = await Context.NewCDPSessionAsync(Page);
        await devTools.SendAsync("Emulation.setEmulatedMedia", new() { ["features"] = new[] { new { name = "prefers-reduced-transparency", value = "no-preference" } } });

        await OpenPreview("theme", $"?sw-section={section}&design=glass&theme={theme}{(accent is null ? null : $"&accent={accent}")}{query}");
    }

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
        Assert.AreEqual("rgba(0, 0, 0, 0) | rgba(0, 0, 0, 0) | rgb(193, 181, 231)", await text.EvaluateAsync<string>(Colors));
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

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnEmptyFieldOrControlAndTheFocusRing_Should_StandOutFromThePage(WorkbenchSurface surface)
    {
        foreach (var theme in new[] { "light", "dark" })
        {
            await OpenTheThemePage("inputs", theme);

            foreach (var (selector, color) in new[] { (".glass-field", "borderTopColor"), (".glass-checkbox:not(.glass-checkbox-on, .glass-checkbox-mixed) .glass-checkbox-box", "borderTopColor"), ("html", "--bit-clr-pri-focus") })
            {
                var contrast = await Page.Locator(selector).First.EvaluateAsync<double>(ContrastWithItsSurface, color);
                Assert.IsGreaterThanOrEqualTo(3, contrast, $"{selector} in {theme}");
            }
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task ReduceTransparency_Should_MakeTheGlassOpaque(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        // What the iOS and macOS app sets when the device asks for less transparency, which WebKit's CSS can't read.
        await Page.EvaluateAsync("() => document.documentElement.setAttribute('data-reduce-transparency', '')");

        Assert.AreEqual("rgb(255, 255, 255) | none", await Page.Locator(".app-bottom-bar .glass-tab-bar").EvaluateAsync<string>(Material));
        Assert.AreEqual("none", await Page.Locator(".app-bottom-bar").EvaluateAsync<string>("bar => getComputedStyle(bar, '::before').backdropFilter"), "The page isn't blurred above the bar either.");

        // And what the Workbench's own switch for it draws.
        await OpenTheThemePage("buttons", "light", query: "&transparency=reduce");

        Assert.AreEqual("rgb(255, 255, 255) | none", await Page.Locator(".app-bottom-bar .glass-tab-bar").EvaluateAsync<string>(Material));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AListOnePicksFrom_Should_BeMoreOpaqueThanAMenu(WorkbenchSurface surface)
    {
        foreach (var (theme, list, menu) in new[] { ("light", "rgba(244, 244, 244, 0.85)", "rgba(244, 244, 244, 0.6)"), ("dark", "rgba(46, 46, 46, 0.85)", "rgba(46, 46, 46, 0.56)") })
        {
            foreach (var (overlay, background) in new[] { ("dropdown", list), ("date", list), ("menu", menu) })
            {
                await OpenTheThemePage("overlays", theme, query: $"&sw-overlay={overlay}");

                await Expect(Page.Locator(".glass-md:visible").First).ToHaveCSSAsync("background-color", background);
            }
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task AnIPhonesView_Should_GrowItsLettersAloneAndDrawNoRefraction(WorkbenchSurface surface)
    {
        // The page's rem stays. Body grows from 17 to 22.1, and at 200% to 23, the largest an iPhone gives it (See glass.ts).
        foreach (var (textScale, body) in new[] { (130, "22.1px"), (200, "23px") })
        {
            await OpenTheThemePage("buttons", "light", query: $"&device=iphone-18-pro&text={textScale}");

            Assert.AreEqual("16px", await Page.Locator("html").EvaluateAsync<string>("html => getComputedStyle(html).fontSize"));
            Assert.AreEqual(body, await StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button)
                .EvaluateAsync<string>("button => getComputedStyle([...button.querySelectorAll('*')].find(element => element.childElementCount === 0 && element.textContent.trim())).fontSize"));
        }

        await Expect(Page.Locator("html")).Not.ToHaveAttributeAsync("data-glass-refraction", "");
    }
    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ANumberFieldACheckboxAndARadio_Should_BeAStepperAndMarksInTheTint(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        // A 92x32 capsule of the tertiary fill, its halves split by a 24px line.
        var stepper = StateOf("BitNumberField", BitSpinButtonMode.Inline.ToString());
        Assert.AreEqual("92 | 32 | rgba(118, 118, 128, 0.12) | 24px",
                        await stepper.EvaluateAsync<string>("state => { const minus = state.querySelector('.glass-stepper-minus'), plus = state.querySelector('.glass-stepper-plus'); const a = minus.getBoundingClientRect(), b = plus.getBoundingClientRect(); return `${Math.round(Math.max(a.right, b.right) - Math.min(a.left, b.left))} | ${Math.round(a.height)} | ${getComputedStyle(minus).backgroundColor} | ${getComputedStyle(plus, '::before').height}`; }"));

        // macOS's mixed checkbox is a white dash on the tint, where bit draws a ringed square.
        var mixed = StateOf("BitCheckbox", WorkbenchStrings.ThemeStateIndeterminate).Locator(".glass-checkbox-box");
        Assert.AreEqual("rgb(18, 118, 198) | 10px | 2px | rgb(255, 255, 255)",
                        await mixed.EvaluateAsync<string>("box => { const dash = getComputedStyle(box, '::after'); return `${getComputedStyle(box).backgroundColor} | ${dash.width} | ${dash.height} | ${dash.backgroundColor}`; }"));

        var radio = StateOf("BitChoiceGroup", WorkbenchStrings.ThemeStateSelected).Locator(".glass-radio-checked .glass-radio");
        Assert.AreEqual("rgb(18, 118, 198) | 50%", await radio.EvaluateAsync<string>("radio => { const style = getComputedStyle(radio); return `${style.backgroundColor} | ${style.borderTopLeftRadius}`; }"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task EverySpinner_Should_BeTheActivityIndicator(WorkbenchSurface surface)
    {
        await OpenTheThemePage("progress", "light");

        // Eight spokes in the secondary label that step round, over whatever bit's loader draws.
        Assert.AreEqual("spokes | steps(8) | rgba(60, 60, 67, 0.8)", await Page.Locator(".glass-loader .glass-activity").First.EvaluateAsync<string>(Spokes));
        Assert.AreEqual("hidden", await Page.Locator(".glass-activity-child").First.EvaluateAsync<string>("child => getComputedStyle(child).visibility"));

        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateLoading).Locator(".glass-activity");
        Assert.AreEqual("spokes | steps(8) | rgb(255, 255, 255)", await button.EvaluateAsync<string>(Spokes));

        await OpenTheThemePage("extras", "light");

        var grid = StateOf("BitDataGrid", WorkbenchStrings.ThemeStateLoading).Locator(".glass-spinner-host > span").First;
        Assert.AreEqual("spokes | steps(8) | rgba(60, 60, 67, 0.8)", await grid.EvaluateAsync<string>(Spokes));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AMessageBoxAndADataGrid_Should_BeAnAlertAndAnInsetGroupedTable(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        // The alert's 48px capsules, the default action last in the tint, its title left-aligned, and no close button.
        var messageBox = StateOf("BitMessageBox", WorkbenchStrings.ThemeStateDefault);
        var actions = messageBox.Locator(".glass-alert-buttons").GetByRole(AriaRole.Button);

        Assert.AreEqual($"{AppStrings.Cancel}, {AppStrings.Save}", string.Join(", ", await actions.AllInnerTextsAsync()));
        Assert.AreEqual(2, await messageBox.GetByRole(AriaRole.Button).CountAsync());
        Assert.AreEqual("48 | rgba(118, 118, 128, 0.12) | rgb(0, 0, 0)", await actions.First.EvaluateAsync<string>(HeightAndColors));
        Assert.AreEqual("48 | rgb(18, 118, 198) | rgb(255, 255, 255)", await actions.Last.EvaluateAsync<string>(HeightAndColors));
        Assert.AreEqual("17px | 600 | start", await messageBox.GetByRole(AriaRole.Heading).EvaluateAsync<string>("title => { const style = getComputedStyle(title); return `${style.fontSize} | ${style.fontWeight} | ${style.textAlign}`; }"));

        // A white card with the card's corners and no lines between its columns; its toolbar's buttons bordered.
        var grid = StateOf("BitDataGrid", WorkbenchStrings.ThemeExtrasSortedByTotalOneOrder).Locator(".orders-grid > *").First;
        Assert.AreEqual("rgb(255, 255, 255) | 26px | none",
                        await grid.EvaluateAsync<string>("grid => { const style = getComputedStyle(grid); const lined = [...grid.querySelectorAll('[role=gridcell], [role=cell]')].some(cell => { const line = getComputedStyle(cell); return line.borderInlineEndWidth !== '0px' && line.borderInlineEndColor !== 'rgba(0, 0, 0, 0)'; }); return `${style.backgroundColor} | ${style.borderTopLeftRadius} | ${lined ? 'lined' : 'none'}`; }"));
        Assert.AreEqual("rgba(118, 118, 128, 0.12) | rgba(0, 0, 0, 0) | rgb(14, 91, 152)", await grid.Locator(".glass-grid-toolbar button").First.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnOpenDisclosureGroup_Should_PointItsChevronDownInEitherDirection(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var list = StateOf("BitAccordionList", WorkbenchStrings.ThemeStateExpanded);
        Assert.AreEqual("90deg, none, none", await list.EvaluateAsync<string>("state => [...state.querySelectorAll('.glass-disclosure')].map(icon => getComputedStyle(icon).rotate).join(', ')"));

        // Right to left, the chevron points left when closed and turns the other way to point down.
        await OpenTheThemePage("extras", "light", query: "&culture=fa-IR");

        Assert.AreEqual("-90deg", await Page.Locator(".glass-disclosure-open .glass-disclosure").First.EvaluateAsync<string>("icon => getComputedStyle(icon).rotate"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AChatSuggestion_Should_BeABorderedCapsule(WorkbenchSurface surface)
    {
        await OpenTheThemePage("ai", "light");

        var suggestion = StateOf("BitAiChat", WorkbenchStrings.ThemeStateEmpty).Locator(".glass-suggestion").First;

        Assert.AreEqual("rgba(118, 118, 128, 0.12) | rgba(0, 0, 0, 0) | rgb(14, 91, 152)", await suggestion.EvaluateAsync<string>(Colors));
        Assert.AreEqual("9999px", await suggestion.EvaluateAsync<string>("chip => getComputedStyle(chip).borderTopLeftRadius"));
    }
}
