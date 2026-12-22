namespace Boilerplate.WorkbenchTests.Features.Inspect;

/// <summary>
/// Dev mode's component panel: each kind of field writes its change into the component's tag, here in a copy of the code. These
/// tests have no hot reload, so what reaches the views is left out; <see cref="HotReload"/> stands in where the panel waits for it.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ComponentPanelChangesUITests : WorkbenchCodeCopyPageTest
{
    // The theme page's sections are files of their own: the icon button is among the buttons, the progress bar under Progress.
    private const string ButtonsSection = "Workbench/Components/Pages/Showcases/Theme/Sections/ButtonsSection.razor";

    private const string ProgressSection = "Workbench/Components/Pages/Showcases/Theme/Sections/ProgressSection.razor";

    private ILocator Panel => Page.Locator(".component-panel");

    private ILocator Status => Panel.Locator(".status");

    private ILocator IconButton => View().GetByLabel(WorkbenchStrings.ThemeIconButton, new() { Exact = true });

    private ILocator ProgressLabel => View().GetByText(WorkbenchStrings.ThemeProgress).First;

    private ILocator Parameter(string name) => Panel.Locator(".parameter").Filter(new() { Has = Page.Locator(".parameter-name", new() { HasTextRegex = new Regex($"^{name}$") }) });

    private ILocator Variable(string shortName) => Panel.Locator(".variable").Filter(new() { Has = Page.Locator(".variable-name", new() { HasTextRegex = new Regex($"^{shortName}$") }) });

    /// <summary>What dotnet watch calls once it has applied a change.</summary>
    private static void HotReload() => WorkbenchComponentSources.UpdateApplication(null);

    /// <summary>The tag in the file of the copy that holds the text.</summary>
    private static string TagHolding(string file, string text)
    {
        var markup = ReadTheCopy(file);
        var at = markup.IndexOf(text, StringComparison.Ordinal);

        // A file caught in the middle of a write may not hold the tag yet.
        return at < 0 ? string.Empty : markup[markup.LastIndexOf('<', at)..(markup.IndexOf("/>", at, StringComparison.Ordinal) + 2)];
    }

    private static Task<string> IconButtonTag(Func<string, bool> holds) => WorkbenchTestReviewer.WaitFor(() => Task.FromResult(TagHolding(ButtonsSection, nameof(WorkbenchStrings.ThemeIconButton))), holds);

    private static Task<string> ProgressTag(Func<string, bool> holds) => WorkbenchTestReviewer.WaitFor(() => Task.FromResult(TagHolding(ProgressSection, $"{nameof(WorkbenchStrings.ThemeProgress)})]")), holds);

    private static Func<string, bool> Has(string text) => tag => tag.Contains(text, StringComparison.Ordinal);

    /// <summary>Opens the theme page on the tab, in Inspect mode, and picks the target.</summary>
    private async Task Pick(ILocator target, string component, string tab)
    {
        await OpenWorkbench("theme", $"?sw-section={tab}");

        await Press(Page.Locator(".modes").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ModeInspect, Exact = true }));
        await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-mode", "inspect");

        await Press(target);
        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(component);
    }

    private Task PickTheIconButton() => Pick(IconButton, nameof(BitButton), "buttons");

    private Task PickTheProgressBar() => Pick(ProgressLabel, nameof(BitProgress), "progress");

    private async Task Type(ILocator field, string text)
    {
        await Expect(field).ToBeEnabledAsync();
        await field.FillAsync(text);
        await field.BlurAsync();
    }

    private Task ExpectSaved() => Expect(Status).ToHaveTextAsync(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ComponentSavedHotReload, "ButtonsSection.razor"));

    [TestMethod]
    public async Task AToggle_Should_WriteItsAttributeBothWaysAndAnotherPickClearTheStatus()
    {
        await PickTheIconButton();

        var rounded = Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch);

        await Press(rounded);

        await IconButtonTag(Has(" Rounded"));
        await ExpectSaved();
        await Expect(rounded).ToBeCheckedAsync();

        await Expect(rounded).ToBeEnabledAsync();
        await Press(rounded);

        await IconButtonTag(Has("Rounded=\"false\""));
        await Expect(rounded).Not.ToBeCheckedAsync();

        var iconOnly = Parameter(nameof(BitButton.IconOnly)).GetByRole(AriaRole.Switch);

        await Expect(iconOnly).ToBeEnabledAsync();
        await Press(iconOnly);
        await IconButtonTag(Has("IconOnly=\"false\""));
        await Expect(iconOnly).ToBeEnabledAsync();

        await Press(iconOnly);

        await IconButtonTag(tag => tag.Contains("IconOnly=\"false\"", StringComparison.Ordinal) is false && tag.Contains("IconOnly", StringComparison.Ordinal));
        await Expect(iconOnly).ToBeCheckedAsync();
        await ExpectSaved();

        await Press(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeButtons, Exact = true }));

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitText));
        await Expect(Status).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ADropdown_Should_WriteTheEnumValueAndNotSetTakeTheAttributeAway()
    {
        await PickTheIconButton();

        var color = Parameter(nameof(BitButton.Color)).GetByRole(AriaRole.Combobox);

        await Press(color);
        await Press(Page.GetByRole(AriaRole.Option, new() { Name = nameof(BitColor.Warning), Exact = true }));

        await IconButtonTag(Has("Color=\"BitColor.Warning\""));
        await ExpectSaved();
        await Expect(color).ToContainTextAsync(nameof(BitColor.Warning));
        await Expect(color).ToBeEnabledAsync();

        await Press(color);
        await Press(Page.GetByRole(AriaRole.Option, new() { Name = WorkbenchStrings.ComponentNotSet, Exact = true }));

        await IconButtonTag(Has("Color=\"null\""));

        HotReload();

        await IconButtonTag(tag => tag.Contains("Color=", StringComparison.Ordinal) is false);
    }

    [TestMethod]
    public async Task ATextField_Should_WriteTheTextEscapedAsNeeded()
    {
        await PickTheIconButton();

        var href = Parameter(nameof(BitButton.Href)).GetByRole(AriaRole.Textbox);

        await Type(href, "https://bitplatform.dev/");

        await IconButtonTag(Has("Href=\"https://bitplatform.dev/\""));
        await ExpectSaved();
        await Expect(href).ToHaveValueAsync("https://bitplatform.dev/");
        await Expect(Parameter(nameof(BitButton.Href)).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ComponentReset })).ToBeVisibleAsync();

        await Type(Parameter(nameof(BitButton.SecondaryText)).GetByRole(AriaRole.Textbox), "Say \"hi\"");

        await IconButtonTag(Has("SecondaryText=\"@(\"Say \\\"hi\\\"\")\""));
    }

    [TestMethod]
    public async Task ANumberField_Should_WriteANumberAndRefuseAnythingElse()
    {
        await PickTheIconButton();

        var delay = Parameter(nameof(BitButton.LoadingDelay)).GetByRole(AriaRole.Textbox);

        await Type(delay, "soon");

        await Expect(Page.GetByText(WorkbenchStrings.ComponentSaveFailed).First).ToBeVisibleAsync();
        Assert.DoesNotContain(nameof(BitButton.LoadingDelay), TagHolding(ButtonsSection, nameof(WorkbenchStrings.ThemeIconButton)));
        await Expect(delay).Not.ToHaveValueAsync("soon");

        await Type(delay, "20");

        await IconButtonTag(Has("LoadingDelay=\"20\""));
    }

    [TestMethod]
    public async Task TheIconPicker_Should_MarkTheCurrentIconAndWriteTheIconPickedOrTyped()
    {
        await PickTheIconButton();

        var row = Parameter(nameof(BitButton.IconName));
        var picker = row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.IconPick });
        var icons = row.GetByRole(AriaRole.Listbox, new() { Name = WorkbenchStrings.IconPick });
        var search = row.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.IconSearch });

        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "false");

        await Press(picker);

        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "true");

        await search.FillAsync("settings");

        await Expect(icons.GetByRole(AriaRole.Option, new() { Name = "Settings", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");

        await Press(picker);

        await Expect(icons).ToHaveCountAsync(0);

        await Press(picker);
        await search.FillAsync("trash");

        await Expect(icons.GetByRole(AriaRole.Option, new() { Name = "Delete", Exact = true })).ToBeVisibleAsync();

        await Press(icons.GetByRole(AriaRole.Option, new() { Name = "Delete", Exact = true }));

        await IconButtonTag(Has("IconName=\"@BitIconName.Delete\""));
        await ExpectSaved();
        await Expect(icons).ToHaveCountAsync(0);
        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(row.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("Delete");

        await Type(row.GetByRole(AriaRole.Textbox), "RecycleBin");

        await IconButtonTag(Has("IconName=\"@BitIconName.RecycleBin\""));
    }

    [TestMethod]
    public async Task TheSuggestions_Should_OfferTheValuesOfTheirKindAndTakeAnyOther()
    {
        await PickTheIconButton();

        var row = Parameter(nameof(BitButton.Target));
        var toggle = row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SuggestShow });

        await Press(toggle);

        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");

        await Press(row.GetByRole(AriaRole.Option, new() { Name = "_blank", Exact = true }));

        await IconButtonTag(Has("Target=\"_blank\""));
        await ExpectSaved();
        await Expect(row.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);
        await Expect(row.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("_blank");

        await Press(toggle);
        await Expect(row.GetByRole(AriaRole.Option, new() { Name = "_blank", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
        await Press(toggle);
        await Expect(row.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);

        await Type(row.GetByRole(AriaRole.Textbox), "preview");

        await IconButtonTag(Has("Target=\"preview\""));
    }

    [TestMethod]
    public async Task AColorParameter_Should_TakeAColorFromItsPickerOrTypedAndShowIt()
    {
        await PickTheProgressBar();

        var row = Parameter(nameof(BitProgress.BarColor));
        var pick = row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ColorPick, Exact = true });

        await Expect(pick).ToHaveAttributeAsync("aria-expanded", "false");
        await Press(pick);
        await Expect(pick).ToHaveAttributeAsync("aria-expanded", "true");

        await row.Locator(".picker [role='slider']").First.ClickAsync(new() { Position = new() { X = 60, Y = 20 } });

        var tag = await ProgressTag(Has("BarColor=\"#"));
        var color = Regex.Match(tag, "BarColor=\"(#[0-9a-fA-F]+)\"").Groups[1].Value;

        await Expect(row.GetByRole(AriaRole.Textbox)).ToHaveValueAsync(color);

        await Press(pick);
        await Expect(row.Locator(".picker")).ToHaveCountAsync(0);

        await Type(row.GetByRole(AriaRole.Textbox), "#ff0000");

        await ProgressTag(Has("BarColor=\"#ff0000\""));
        await Expect(row.Locator(".swatch")).ToHaveCSSAsync("background-color", "rgb(255, 0, 0)");
    }

    [TestMethod]
    public async Task APartOfStyles_Should_BeWrittenWithTheOthersKeptAndBackToDefaultTakeThemAway()
    {
        await PickTheIconButton();

        var styles = Parameter("Styles");
        var root = styles.GetByRole(AriaRole.Textbox, new() { Name = nameof(BitButtonClassStyles.Root), Exact = true });
        var icon = styles.GetByRole(AriaRole.Textbox, new() { Name = nameof(BitButtonClassStyles.Icon), Exact = true });
        var reset = styles.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ComponentReset });

        await Expect(reset).ToHaveCountAsync(0);

        await Type(root, "color: red");

        await IconButtonTag(Has("Styles=\"@(new() { Root = \"color: red\" })\""));
        await ExpectSaved();
        await Expect(root).ToHaveValueAsync("color: red");

        await Type(icon, "margin: 0");

        await IconButtonTag(tag => tag.Contains("Root = \"color: red\"", StringComparison.Ordinal) && tag.Contains("Icon = \"margin: 0\"", StringComparison.Ordinal));

        HotReload();

        await Expect(reset).ToBeVisibleAsync();
        await Expect(root).ToHaveValueAsync("color: red");

        await Press(reset);

        await IconButtonTag(Has("Styles=\"null\""));

        HotReload();

        await IconButtonTag(tag => tag.Contains("Styles", StringComparison.Ordinal) is false);
    }

    [TestMethod]
    public async Task CssVariables_Should_GoIntoTheStyleTogetherAndLeaveItWhenCleared()
    {
        await PickTheIconButton();

        await Type(Variable("btn-pad-ntx").GetByRole(AriaRole.Textbox), "3px");
        await IconButtonTag(Has("Style=\"--bit-btn-pad-ntx: 3px;"));

        // Its text color is a plain one in every design system; Material's state background is a color-mix(), which shows no swatch.
        await Type(Variable("btn-sfg").GetByRole(AriaRole.Textbox), "#00ff00");

        await IconButtonTag(tag => tag.Contains("--bit-btn-sfg: #00ff00;", StringComparison.Ordinal) && tag.Contains("--bit-btn-pad-ntx: 3px;", StringComparison.Ordinal));
        await ExpectSaved();
        await Expect(Variable("btn-sfg").Locator(".swatch")).ToHaveCSSAsync("background-color", "rgb(0, 255, 0)");

        var radius = Variable("btn-radius");

        await Press(radius.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SuggestShow }));
        await Press(radius.GetByRole(AriaRole.Option, new() { Name = "0.5rem", Exact = true }));

        await IconButtonTag(Has("--bit-btn-radius: 0.5rem;"));
        await Expect(radius.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("0.5rem");

        await Type(Variable("btn-pad-ntx").GetByRole(AriaRole.Textbox), string.Empty);

        await IconButtonTag(tag => tag.Contains("--bit-btn-sfg: #00ff00;", StringComparison.Ordinal) && tag.Contains("--bit-btn-radius: 0.5rem;", StringComparison.Ordinal) && tag.Contains("btn-pad-ntx", StringComparison.Ordinal) is false);
    }

    [TestMethod]
    public async Task BackToDefault_Should_WriteTheDefaultForHotReloadThenTakeTheAttributeAway()
    {
        await PickTheIconButton();

        var row = Parameter(nameof(BitButton.IconOnly));
        var other = Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch);

        await Press(row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ComponentReset }));

        await IconButtonTag(Has("IconOnly=\"false\""));
        await Expect(other).ToBeDisabledAsync();

        HotReload();

        await IconButtonTag(tag => tag.Contains("IconOnly", StringComparison.Ordinal) is false);
        await Expect(other).ToBeEnabledAsync();
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ComponentReset })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task HotReload_Should_ReadTheComponentAgainFromItsTag()
    {
        await PickTheIconButton();

        var names = Panel.Locator("section").Filter(new() { Has = Page.GetByText(WorkbenchStrings.ComponentParameters, new() { Exact = true }) }).Locator(".parameter-name");

        await Press(Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch));
        await IconButtonTag(Has(" Rounded"));
        await ExpectSaved();

        await Expect(names.Nth(2)).ToHaveTextAsync(nameof(BitButton.Title));

        HotReload();

        await Expect(names.Nth(2)).ToHaveTextAsync(nameof(BitButton.Rounded));
        await Expect(Panel.Locator(".source")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AFileThatIsGone_Should_SayTheChangeWasNotSavedAndPutTheFieldBack()
    {
        await PickTheIconButton();

        var rounded = Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch);

        File.Delete(InTheCopy(ButtonsSection));

        await Press(rounded);

        await Expect(Page.GetByText(WorkbenchStrings.ComponentSaveFailed).First).ToBeVisibleAsync();
        await Expect(Status).ToHaveCountAsync(0);
        await Expect(rounded).Not.ToBeCheckedAsync();
    }
}
