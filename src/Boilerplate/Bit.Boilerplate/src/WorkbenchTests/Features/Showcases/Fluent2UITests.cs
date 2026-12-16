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

    private Task OpenTheThemePage(string section, string theme) => OpenPreview("theme", $"?sw-section={section}&design=fluent2&theme={theme}");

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

        var item = StateOf("BitMenuButton", WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Menuitem, new() { IncludeHidden = true }).First;

        Assert.AreEqual("400 | 4px | 6px 8px",
                        await item.EvaluateAsync<string>("item => { const style = getComputedStyle(item); return `${style.fontWeight} | ${style.borderRadius} | ${style.padding}`; }"));
    }
}
