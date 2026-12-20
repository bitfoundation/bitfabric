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
    public async Task ANumberFieldAndADropdown_Should_FloatTheirLabelsLikeATextField(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        const string Label = "label => { const style = getComputedStyle(label); return `${style.top} | ${style.fontSize} | ${style.color}`; }";

        var numberField = StateOf("BitNumberField", WorkbenchStrings.ThemeStateDefault);
        var label = numberField.Locator(".m3-float-label");

        // Holding a value, the label sits on the outline in body-small on-surface-variant, and in primary once focused.
        Assert.AreEqual("0px | 12px | rgb(67, 71, 78)", await label.EvaluateAsync<string>(Label));

        await numberField.GetByRole(AriaRole.Spinbutton).FocusAsync();

        await WorkbenchTestReviewer.WaitFor(() => label.EvaluateAsync<string>(Label), focused => focused is "0px | 12px | rgb(55, 97, 142)");

        Assert.AreEqual("0px | 12px | rgb(67, 71, 78)", await StateOf("BitDropdown", WorkbenchStrings.ThemeStatePlaceholder).Locator(".m3-float-label").EvaluateAsync<string>(Label));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ACheckbox_Should_LayItsFortyPixelStateLayerOnHover(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        const string Layer = "layer => { const style = getComputedStyle(layer, '::before'); return `${style.width} | ${style.opacity}`; }";

        Assert.AreEqual("40px | 0", await StateOf("BitCheckbox", WorkbenchStrings.ThemeStateUnchecked).Locator(".m3-checkbox-layer").EvaluateAsync<string>(Layer));
        Assert.AreEqual("40px | 0.08", await StateOf("BitCheckbox", WorkbenchStrings.ThemeStateHover).Locator(".m3-checkbox-layer").EvaluateAsync<string>(Layer));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ASearchBoxAndACodeCell_Should_BeASearchBarAndAnOutlinedField(WorkbenchSurface surface)
    {
        await OpenTheThemePage("inputs", "light");

        // A 56px surface-container-high pill.
        var bar = StateOf("BitSearchBox", WorkbenchStrings.ThemeStateEmpty).Locator(".m3-search");
        Assert.AreEqual("56 | rgb(231, 232, 238) | pill",
                        await bar.EvaluateAsync<string>("bar => { const style = getComputedStyle(bar); const height = Math.round(bar.getBoundingClientRect().height); return `${height} | ${style.backgroundColor} | ${parseFloat(style.borderTopLeftRadius) >= height / 2 ? 'pill' : style.borderTopLeftRadius}`; }"));

        var cell = StateOf("BitOtpInput", WorkbenchStrings.ThemeStateEmpty).Locator(".m3-otp-cell").First;
        const string Outline = "cell => { const style = getComputedStyle(cell); return `${style.borderTopColor} | ${style.boxShadow}`; }";

        Assert.AreEqual("rgb(115, 119, 127) | none", await cell.EvaluateAsync<string>(Outline));

        await cell.FocusAsync();

        // Focused, its outline turns 2px primary inside the cell, with no ring outside it.
        await WorkbenchTestReviewer.WaitFor(() => cell.EvaluateAsync<string>(Outline), focused => focused is "rgb(55, 97, 142) | rgb(55, 97, 142) 0px 0px 0px 1px inset");
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AnActionButtonAndAToggleButton_Should_BeATextButtonAndATonalToggle(WorkbenchSurface surface)
    {
        await OpenTheThemePage("buttons", "light");

        // A primary text button, 12px before its icon and 16px after its label.
        var action = StateOf("BitActionButton", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button);
        Assert.AreEqual("rgba(0, 0, 0, 0) | rgb(55, 97, 142) | 12px | 16px",
                        await action.EvaluateAsync<string>("button => { const style = getComputedStyle(button); return `${style.backgroundColor} | ${style.color} | ${style.paddingInlineStart} | ${style.paddingInlineEnd}`; }"));

        // Off, on surface-container in on-surface-variant.
        var toggle = StateOf("BitToggleButton", WorkbenchStrings.ThemeStateOff).GetByRole(AriaRole.Button);
        Assert.AreEqual("rgb(236, 238, 244) | rgb(236, 238, 244) | rgb(67, 71, 78)", await toggle.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ATagWithoutAColor_Should_BeAThirtyTwoPixelChip(WorkbenchSurface surface)
    {
        await OpenTheThemePage("notifications", "light");

        var tag = StateOf("BitTag", WorkbenchStrings.ThemeNotificationsDismissible).Locator(".state-sample > *").First;
        Assert.AreEqual("rgb(242, 243, 250) | rgb(195, 198, 207) | rgb(67, 71, 78)", await tag.EvaluateAsync<string>(Colors));
        Assert.AreEqual("32 | 8px", await tag.EvaluateAsync<string>("tag => `${Math.round(tag.getBoundingClientRect().height)} | ${getComputedStyle(tag).borderTopLeftRadius}`"));

        // Selected, it fills with secondary-container.
        var selected = StateOf("BitTag", WorkbenchStrings.ThemeStateSelected).Locator(".state-sample > *").First;
        Assert.AreEqual("rgb(215, 227, 248) | rgb(215, 227, 248) | rgb(60, 72, 88)", await selected.EvaluateAsync<string>(Colors));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ACard_Should_BeAnElevatedCardThatRisesOnHover(WorkbenchSurface surface)
    {
        await OpenTheThemePage("surfaces", "light");

        const string Card = "card => { const style = getComputedStyle(card); return `${style.backgroundColor} | ${style.borderTopLeftRadius} | ${style.boxShadow}`; }";

        // surface-container-low at level 1, and level 2 under the pointer.
        Assert.AreEqual("rgb(242, 243, 250) | 12px | rgba(0, 0, 0, 0.3) 0px 1px 2px 0px, rgba(0, 0, 0, 0.15) 0px 1px 3px 1px",
                        await StateOf("BitCard", WorkbenchStrings.ThemeSurfacesTitleBodyAndActions).Locator(".state-sample > *").First.EvaluateAsync<string>(Card));
        Assert.EndsWith("rgba(0, 0, 0, 0.15) 0px 2px 6px 2px",
                        await StateOf("BitCard", WorkbenchStrings.ThemeStateHover).Locator(".state-sample > *").First.EvaluateAsync<string>(Card));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AMessageBox_Should_EndInTextButtonsWithTheConfirmingOneLast(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var messageBox = StateOf("BitMessageBox", WorkbenchStrings.ThemeStateDefault);
        var actions = messageBox.Locator(".m3-message-box-actions").GetByRole(AriaRole.Button);

        Assert.AreEqual($"{AppStrings.Cancel}, {AppStrings.Save}", string.Join(", ", await actions.AllInnerTextsAsync()));
        Assert.AreEqual("rgba(0, 0, 0, 0) | rgba(0, 0, 0, 0) | rgb(55, 97, 142)", await actions.Last.EvaluateAsync<string>(Colors));

        // Its title in headline-small.
        Assert.AreEqual("24px | 400", await messageBox.GetByRole(AriaRole.Heading).EvaluateAsync<string>("title => { const style = getComputedStyle(title); return `${style.fontSize} | ${style.fontWeight}`; }"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ADataGrid_Should_BeDrawnOnTheSurfaceItSitsOn(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var grid = StateOf("BitDataGrid", WorkbenchStrings.ThemeExtrasSortedByTotalOneOrder).Locator(".orders-grid > *").First;

        // The page's surface on the grid, its titles and its cells.
        Assert.AreEqual("rgb(248, 249, 255) | rgb(248, 249, 255) | rgb(248, 249, 255)",
                        await grid.EvaluateAsync<string>("grid => [grid, grid.querySelector('[role=columnheader]'), grid.querySelector('[role=rowheader]')].map(part => getComputedStyle(part).backgroundColor).join(' | ')"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AFocusedEditor_Should_DrawATwoPixelPrimaryOutline(WorkbenchSurface surface)
    {
        await OpenTheThemePage("extras", "light");

        var editor = StateOf("BitRichTextEditor", WorkbenchStrings.ThemeStatePlaceholder).Locator(".m3-editor");
        const string Outline = "editor => { const style = getComputedStyle(editor); return `${style.borderTopColor} | ${style.borderTopLeftRadius} | ${style.boxShadow}`; }";

        Assert.AreEqual("rgb(115, 119, 127) | 4px | none", await editor.EvaluateAsync<string>(Outline));

        var text = editor.Locator(".m3-editor-input");
        await text.FocusAsync();

        await WorkbenchTestReviewer.WaitFor(() => editor.EvaluateAsync<string>(Outline), focused => focused is "rgb(55, 97, 142) | 4px | rgb(55, 97, 142) 0px 0px 0px 1px inset");
        Assert.AreEqual("none", await text.EvaluateAsync<string>("text => getComputedStyle(text).outlineStyle"));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task AChatSuggestion_Should_BeASuggestionChip(WorkbenchSurface surface)
    {
        await OpenTheThemePage("ai", "light");

        var suggestion = StateOf("BitAiChat", WorkbenchStrings.ThemeStateEmpty).Locator(".m3-suggestion").First;

        Assert.AreEqual("rgba(0, 0, 0, 0) | rgb(195, 198, 207) | rgb(67, 71, 78)", await suggestion.EvaluateAsync<string>(Colors));
        Assert.AreEqual("32 | 8px", await suggestion.EvaluateAsync<string>("chip => `${Math.round(chip.getBoundingClientRect().height)} | ${getComputedStyle(chip).borderTopLeftRadius}`"));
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
