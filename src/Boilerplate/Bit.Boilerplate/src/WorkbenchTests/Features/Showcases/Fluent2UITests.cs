namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>
/// The Fluent 2 design system on the Theme page, measured against the values of @fluentui/tokens and Fluent UI React v9.
/// </summary>
[TestClass, TestCategory("UITest")]
public class Fluent2UITests : ShowcaseUITest
{
    private const string Colors = "element => { const style = getComputedStyle(element); return [style.backgroundColor, style.borderTopColor, style.color].join(' | '); }";

    private ILocator StateOf(string component, string state) => Page.Locator(".component")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = component, Level = 3, Exact = true }) })
        .Locator(".state").Filter(new() { Has = Page.GetByText(state, new() { Exact = true }) });

    private Task OpenTheThemePage(string section, string theme, string? accent = null)
        => OpenPreview("theme", $"?sw-section={section}&design=fluent2&theme={theme}{(accent is null ? null : $"&accent={accent}")}");

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnOutlineButton_Should_BeFluentsNeutralDefaultButton(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Outline}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        Assert.AreEqual("rgb(255, 255, 255) | rgb(209, 209, 209) | rgb(36, 36, 36)", await button.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APrimaryButtonInDark_Should_BeTheBrandBackgroundWithWhiteText(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "dark");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        Assert.AreEqual("rgb(17, 94, 163) | rgba(0, 0, 0, 0) | rgb(255, 255, 255)", await button.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APickedAccent_Should_ReachWhatReadsFluentsOwnBrandColors(WorkbenchSurface surface)
    {
        await OpenTheThemePage("navs", "light", "6750a4");

        // The current page of a pagination is one of them.
        var currentPage = Page.Locator(".component").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = "BitPagination", Level = 3, Exact = true }) })
                              .Locator("[aria-current]").First;

        await WorkbenchTestReviewer.WaitFor(() => currentPage.EvaluateAsync<string>("page => getComputedStyle(page).backgroundColor"),
                                            color => color is "rgb(103, 80, 164)");
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APrimaryButtonInDark_Should_KeepItsWhiteLabelReadable_OnAPickedAccent(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "dark", "ca5010");

        foreach (var state in new[] { WorkbenchStrings.ThemeStateDefault, WorkbenchStrings.ThemeStateHover, WorkbenchStrings.ThemeStatePressed })
        {
            var button = StateOf($"BitButton · {BitVariant.Fill}", state).GetByRole(AriaRole.Button);

            Assert.AreEqual("rgb(255, 255, 255)", await button.EvaluateAsync<string>("button => getComputedStyle(button).color"));

            // Drawn on a canvas, since a color of color-mix() isn't computed as rgb().
            var fill = await button.EvaluateAsync<string>("""
                button => {
                    const canvas = document.createElement('canvas').getContext('2d');
                    canvas.fillStyle = getComputedStyle(button).backgroundColor;
                    canvas.fillRect(0, 0, 1, 1);
                    return '#' + [...canvas.getImageData(0, 0, 1, 1).data.slice(0, 3)].map(part => part.toString(16).padStart(2, '0')).join('');
                }
                """);

            Assert.IsGreaterThanOrEqualTo(4.5, BitThemeColorContrast.GetContrastRatio("#FFFFFF", fill), $"{state}: {fill}");
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AFocusedButton_Should_DrawItsRingInside(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        var button = StateOf($"BitButton · {BitVariant.Fill}", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);

        await button.FocusAsync();

        Assert.IsTrue(await button.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));

        // The border, then a 1px line inside it and a light one inside that; nothing outside the button.
        await WorkbenchTestReviewer.WaitFor(() => button.EvaluateAsync<string>("button => { const style = getComputedStyle(button); return `${style.borderTopColor} | ${style.boxShadow}`; }"),
                                            ring => ring is "rgb(0, 0, 0) | rgb(0, 0, 0) 0px 0px 0px 1px inset, rgb(255, 255, 255) 0px 0px 0px 2px inset");
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AFocusedTextField_Should_DrawTheBrandUnderlineAndNoRing(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        var input = StateOf("BitTextField", WorkbenchStrings.ThemeStateFilled).GetByRole(AriaRole.Textbox);
        var field = input.Locator("xpath=ancestor::*[contains(concat(' ', @class, ' '), ' fluent2-field ')][1]");

        // The side strokes, and the darker bottom stroke the underline grows over.
        Assert.AreEqual("rgb(209, 209, 209) | rgb(97, 97, 97)",
                        await field.EvaluateAsync<string>("field => { const style = getComputedStyle(field); return `${style.borderTopColor} | ${style.borderBottomColor}`; }"));

        await input.FocusAsync();

        await WorkbenchTestReviewer.WaitFor(() => field.EvaluateAsync<string>("field => { const line = getComputedStyle(field, '::after'); return `${line.transform} | ${line.borderBottomColor}`; }"),
                                            underline => underline is "matrix(1, 0, 0, 1, 0, 0) | rgb(15, 108, 189)");

        // Every shadow left on the field is either empty or transparent, so nothing rings it.
        Assert.AreEqual(0, await field.EvaluateAsync<int>("""
            field => getComputedStyle(field).boxShadow.split(/,(?![^(]*\))/)
                .filter(shadow => shadow.trim() !== 'none' && shadow.includes('rgba(0, 0, 0, 0)') === false && /0px 0px 0px 0px/.test(shadow) === false).length
            """));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AMenuItem_Should_BeRegularAndRounded(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        // A menu has its items only while it is open, which moves it out of its state.
        await Press(StateOf("BitMenuButton", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button));

        var menu = Page.Locator(".fluent2-menu-popup").Locator("visible=true");
        var item = menu.GetByRole(AriaRole.Menuitem).First;

        Assert.AreEqual("400 | 4px | 6px 8px",
                        await item.EvaluateAsync<string>("item => { const style = getComputedStyle(item); return `${style.fontWeight} | ${style.borderRadius} | ${style.padding}`; }"));

        // Rounded all round, the top corners included.
        Assert.AreEqual("4px", await menu.EvaluateAsync<string>("popup => getComputedStyle(popup).borderRadius"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ADisabledCheckbox_Should_TakeTheDisabledStrokeAndNoFill(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        foreach (var state in new[] { WorkbenchStrings.ThemeDisabled, WorkbenchStrings.ThemeStateDisabledChecked })
        {
            var box = StateOf("BitCheckbox", state).Locator(".fluent2-checkbox-box");

            Assert.AreEqual("rgba(0, 0, 0, 0) | rgb(224, 224, 224)",
                            await box.EvaluateAsync<string>("box => { const style = getComputedStyle(box); return `${style.backgroundColor} | ${style.borderTopColor}`; }"), state);
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AFocusedCodeCell_Should_DrawTheBrandUnderlineAndNoRing(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        var cell = StateOf("BitOtpInput", WorkbenchStrings.ThemeStateEmpty).Locator(".fluent2-input").First;
        const string strokes = "cell => { const style = getComputedStyle(cell); return `${style.borderTopColor} | ${style.borderBottomColor}`; }";

        Assert.AreEqual("rgb(209, 209, 209) | rgb(97, 97, 97)", await cell.EvaluateAsync<string>(strokes));

        await cell.FocusAsync();

        await WorkbenchTestReviewer.WaitFor(() => cell.EvaluateAsync<string>(strokes), focused => focused is "rgb(179, 179, 179) | rgb(15, 108, 189)");

        Assert.AreEqual(0, await cell.EvaluateAsync<int>("""
            cell => getComputedStyle(cell).boxShadow.split(/,(?![^(]*\))/)
                .filter(shadow => shadow.trim() !== 'none' && shadow.includes('rgba(0, 0, 0, 0)') === false && /0px 0px 0px 0px/.test(shadow) === false).length
            """));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ATagWithoutAColor_Should_BeFluentsNeutralTag(WorkbenchSurface surface)
    {
        await OpenTheThemePage("notifications", "light");

        var tag = StateOf("BitTag", WorkbenchStrings.ThemeNotificationsDismissible).Locator(".state-sample > *").First;

        Assert.AreEqual("rgb(245, 245, 245) | rgba(0, 0, 0, 0) | rgb(66, 66, 66)", await tag.EvaluateAsync<string>(Colors));
        Assert.AreEqual(32, await tag.EvaluateAsync<double>("tag => tag.getBoundingClientRect().height"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AShimmerInDark_Should_DrawFluentsStencil(WorkbenchSurface surface)
    {
        await OpenTheThemePage("progress", "dark");

        var line = StateOf("BitShimmer", WorkbenchStrings.ThemeProgressLine).Locator(".fluent2-stencil").First;

        Assert.AreEqual("rgb(87, 87, 87)", await line.EvaluateAsync<string>("line => getComputedStyle(line).backgroundColor"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ADialog_Should_PadItsSurfaceAndKeepItsCancelButtonNeutral(WorkbenchSurface surface)
    {
        await OpenTheThemePage("surfaces", "light");

        await StateOf("BitDialog", WorkbenchStrings.ThemeSurfacesOpensFromAButton).GetByRole(AriaRole.Button).ClickAsync();

        var cancel = Page.Locator(".fluent2-dialog-cancel").Filter(new() { Visible = true });
        await Expect(cancel).ToBeVisibleAsync();

        Assert.AreEqual("rgb(255, 255, 255) | rgb(209, 209, 209) | rgb(36, 36, 36)", await cancel.EvaluateAsync<string>(Colors));
        Assert.AreEqual("24px 24px 8px", await Page.Locator(".fluent2-dialog-header").Filter(new() { Visible = true })
                                                   .EvaluateAsync<string>("header => getComputedStyle(header).padding"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ADataGridHeader_Should_BeRegularOnTheGridsSurface(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var header = StateOf("BitDataGrid", WorkbenchStrings.ThemeExtrasSortedByTotalOneOrder).GetByRole(AriaRole.Columnheader).Last;

        Assert.AreEqual("400 | rgb(255, 255, 255)",
                        await header.EvaluateAsync<string>("header => { const style = getComputedStyle(header); return `${style.fontWeight} | ${style.backgroundColor}`; }"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AMessageBoxsAnswer_Should_BeTheBrandButton(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var save = StateOf("BitMessageBox", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true });

        Assert.AreEqual("rgb(15, 108, 189) | rgba(0, 0, 0, 0) | rgb(255, 255, 255)", await save.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AChatSuggestionAndARiskyAllowInDark_Should_KeepTheirOwnColors(WorkbenchSurface surface)
    {
        await OpenTheThemePage("ai", "dark");

        var suggestion = StateOf("BitAiEmptyState", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button).First;
        var allow = StateOf("BitAiToolApproval", nameof(BitAiToolRisk.Destructive)).GetByRole(AriaRole.Button, new() { Name = "Allow", Exact = true });

        Assert.AreEqual("rgb(31, 31, 31) | rgb(31, 31, 31) | rgb(255, 255, 255)", await suggestion.EvaluateAsync<string>(Colors));
        Assert.AreEqual("rgb(220, 98, 109)", await allow.EvaluateAsync<string>("button => getComputedStyle(button).backgroundColor"));
    }
}
