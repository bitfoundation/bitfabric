namespace Boilerplate.WorkbenchTests.Features.Inspect;

/// <summary>Inspect mode: the card over what's under the pointer, and the panel a click opens, with an agent or without one.</summary>
[TestClass, TestCategory("UITest")]
public class InspectUITests : WorkbenchCodeCopyPageTest
{
    /// <summary>The file the theme page's buttons are written in, the icon button the tests pick among them.</summary>
    private const string ButtonsSection = "Workbench/Components/Pages/Showcases/Theme/Sections/ButtonsSection.razor";

    /// <summary>The theme page shows one tab at a time; its icon button and its Buttons heading are on this one.</summary>
    private const string ButtonsTab = "?sw-section=buttons";

    private const string StoreView = "?device=store-play-phone&backdrop=ocean";

    private ILocator Panel => Page.Locator(".component-panel");

    private ILocator Card => View().Locator(".wb-info");

    private ILocator IconButton => View().GetByLabel(WorkbenchStrings.ThemeIconButton, new() { Exact = true });

    private ILocator SectionHeading => View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeButtons, Exact = true });

    private ILocator Mode(string name) => Page.Locator(".modes").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Parameter(string name) => Panel.Locator(".parameter").Filter(new() { Has = Page.Locator(".parameter-name", new() { HasTextRegex = new Regex($"^{name}$") }) });

    private ILocator Section(string title) => Panel.Locator("section").Filter(new() { Has = Page.GetByText(title, new() { Exact = true }) });

    private ILocator Variable(string shortName) => Panel.Locator(".variable").Filter(new() { Has = Page.Locator(".variable-name", new() { HasTextRegex = new Regex($"^{shortName}$") }) });

    private async Task SetMode(string name, string? frameMode)
    {
        await Press(Mode(name));

        await Expect(Mode(name)).ToHaveAttributeAsync("aria-pressed", "true");

        if (frameMode is null)
        {
            await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", new Regex("."));
        }
        else
        {
            await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-mode", frameMode);
        }
    }

    /// <summary>Opens the page in Inspect mode; the theme page opens on its Buttons tab unless the query names another.</summary>
    private async Task Inspect(string pageKey = "theme", string query = "")
    {
        var isOnButtonsTab = pageKey is "theme" && query.Contains("sw-section=", StringComparison.Ordinal) is false;

        await OpenWorkbench(pageKey, isOnButtonsTab is false ? query : query.Length == 0 ? ButtonsTab : $"{query}&{ButtonsTab[1..]}");
        await SetMode(WorkbenchStrings.ModeInspect, "inspect");
    }

    private async Task PickTheIconButton()
    {
        await Inspect();
        await Press(IconButton);
        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
    }

    /// <summary>Writes an attribute into the icon button's tag in the copy, as an edit the running code doesn't have yet.</summary>
    private static void AddToTheIconButton(string attribute)
    {
        var file = InTheCopy(ButtonsSection);

        File.WriteAllText(file, File.ReadAllText(file).Replace("<BitButton IconOnly IconName=\"@BitIconName.Settings\"", $"<BitButton {attribute} IconOnly IconName=\"@BitIconName.Settings\"", StringComparison.Ordinal));
    }

    private static string LineOf(string text) => (Array.FindIndex(ReadTheCopy(ButtonsSection).ReplaceLineEndings().Split(Environment.NewLine), line => line.Contains(text, StringComparison.Ordinal)) + 1).ToString(CultureInfo.InvariantCulture);

    [TestMethod]
    public async Task TheCard_Should_DescribeWhatIsUnderThePointerAndLeaveWithIt()
    {
        await Inspect(query: "?theme=dark");

        await SectionHeading.HoverAsync();

        var width = await SectionHeading.EvaluateAsync<int>("e => Math.round(e.getBoundingClientRect().width)");
        var height = await SectionHeading.EvaluateAsync<int>("e => Math.round(e.getBoundingClientRect().height)");
        var fontSize = await SectionHeading.EvaluateAsync<string>("e => getComputedStyle(e).fontSize");

        await Expect(Card).ToBeVisibleAsync();
        await Expect(Card).ToContainTextAsync($"{nameof(BitText)} h2", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync(FormattableString.Invariant($"{width} × {height}"), new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync(new Regex(@"padding \d.* · margin \d"), new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync($"font {fontSize}", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync(new Regex("color --bit-clr-"), new() { UseInnerText = true });
        await Expect(Card).Not.ToContainTextAsync(WorkbenchStrings.NotFromTheme, new() { UseInnerText = true });
        await Expect(View().Locator(".wb-hover")).ToBeVisibleAsync();

        await View().Locator("body").EvaluateAsync("""
            body => {
                const sample = document.createElement('div');
                sample.id = 'sample';
                sample.textContent = 'Sample';
                sample.style.cssText = 'position: fixed; top: 180px; left: 40px; z-index: 99; color: #123456; background-color: #654321; border: 2px solid #abcdef; border-radius: 7px; padding: 3px 4px 5px 6px; margin: 1px';
                body.appendChild(sample);
            }
            """);

        await View().Locator("#sample").HoverAsync();

        await Expect(Card).ToContainTextAsync("padding 3 4 5 6 · margin 1", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync($"color rgb(18, 52, 86) · {WorkbenchStrings.NotFromTheme}", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync($"background rgb(101, 67, 33) · {WorkbenchStrings.NotFromTheme}", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync($"border 2px rgb(171, 205, 239) · {WorkbenchStrings.NotFromTheme}", new() { UseInnerText = true });
        await Expect(Card).ToContainTextAsync("radius 7px", new() { UseInnerText = true });

        await View().Locator("#sample").EvaluateAsync("e => e.remove()");

        await Page.Locator(".brand").HoverAsync();
        await Expect(Card).ToBeHiddenAsync();
        await Expect(View().Locator(".wb-hover")).ToBeHiddenAsync();

        await SectionHeading.HoverAsync();
        await Expect(Card).ToBeVisibleAsync();

        await SetMode(WorkbenchStrings.ModeBrowse, null);
        await Expect(Card).ToBeHiddenAsync();
        await Expect(View().Locator(".wb-hover")).ToBeHiddenAsync();

        await SectionHeading.HoverAsync();
        await Expect(Card).ToBeHiddenAsync();

        await SetMode(WorkbenchStrings.ModeText, "text");

        await Page.Locator(".brand").HoverAsync();
        await SectionHeading.HoverAsync();

        await Expect(View().Locator(".wb-hover")).ToBeVisibleAsync();
        await Expect(Card).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task Inspect_Should_AskForAPickFromAnyTabUntilItEnds()
    {
        await OpenWorkbench("theme", ButtonsTab);
        await OpenTab(WorkbenchModes.ChecksColumn);

        await Expect(Mode(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");

        await SetMode(WorkbenchStrings.ModeInspect, "inspect");

        await Expect(Page.Locator("#wb-tab-view")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelHint)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".parameter")).ToHaveCountAsync(0);

        await OpenTab(WorkbenchModes.ChecksColumn);
        await Expect(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.RunChecks })).ToBeVisibleAsync();
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Mode(WorkbenchStrings.ModeInspect)).ToHaveAttributeAsync("aria-pressed", "true");

        await OpenTab(WorkbenchModes.ViewColumn);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelHint)).ToBeVisibleAsync();

        await Press(IconButton);
        await Expect(Panel.Locator(".parameter").First).ToBeVisibleAsync();
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelHint)).ToHaveCountAsync(0);

        await SetMode(WorkbenchStrings.ModeBrowse, null);
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeDark, Exact = true })).ToBeVisibleAsync();

        await SetMode(WorkbenchStrings.ModeInspect, "inspect");
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelHint)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task APick_Should_ShowItsSourceFileParametersStylesAndCssVariables()
    {
        await PickTheIconButton();

        var source = Panel.Locator(".source");

        await Expect(source).ToHaveTextAsync($"ButtonsSection.razor:{LineOf(nameof(WorkbenchStrings.ThemeIconButton))}");
        await Expect(source).ToHaveAttributeAsync("title", ButtonsSection);

        var own = Section(WorkbenchStrings.ComponentParameters);
        var inherited = Section(WorkbenchStrings.ComponentInheritedParameters);

        await Expect(own.Locator(".parameter-name").First).ToHaveTextAsync(nameof(BitButton.IconName));

        Assert.AreSequenceEqual(new[] { nameof(BitButton.IconName), nameof(BitButton.IconOnly), nameof(BitButton.Title) }, (await own.Locator(".parameter-name").AllInnerTextsAsync()).Take(3).ToArray());
        await Expect(inherited.Locator(".parameter-name").First).ToHaveTextAsync(nameof(BitComponentBase.AriaLabel));

        await Expect(own.Locator(".parameter-name").GetByText(nameof(BitButton.Rounded), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(inherited.Locator(".parameter-name").GetByText(nameof(BitComponentBase.Style), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(own.Locator(".parameter-name").GetByText(nameof(BitComponentBase.Style), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Parameter(nameof(BitButton.IconOnly)).Locator(".parameter-head")).ToHaveAttributeAsync("data-doc", new Regex(@"\w"));

        await Expect(Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch)).ToBeVisibleAsync();
        await Expect(Parameter(nameof(BitButton.IconOnly)).GetByRole(AriaRole.Switch)).ToBeCheckedAsync();
        await Expect(Parameter(nameof(BitButton.Color)).GetByRole(AriaRole.Combobox)).ToContainTextAsync(WorkbenchStrings.ComponentNotSet);
        await Expect(Parameter(nameof(BitButton.IconName)).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.IconPick })).ToBeVisibleAsync();
        await Expect(Parameter(nameof(BitButton.IconName)).GetByRole(AriaRole.Textbox)).ToHaveValueAsync("Settings");
        await Expect(Parameter(nameof(BitButton.Target)).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SuggestShow })).ToBeVisibleAsync();
        await Expect(Parameter(nameof(BitButton.Href)).GetByRole(AriaRole.Textbox)).ToHaveAttributeAsync("placeholder", WorkbenchStrings.ComponentNotSet);
        await Expect(Parameter(nameof(BitButton.Href)).GetByRole(AriaRole.Button)).ToHaveCountAsync(0);

        var title = Parameter(nameof(BitButton.Title));

        await Expect(title.Locator("code")).ToHaveTextAsync($"@Localizer[nameof(WorkbenchStrings.{nameof(WorkbenchStrings.ThemeIconButton)})]");
        await Expect(title.GetByRole(AriaRole.Textbox)).ToHaveCountAsync(0);
        await Expect(title.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);

        await Expect(Section(WorkbenchStrings.ComponentStyles).Locator(".parameter-name")).ToHaveTextAsync(["Classes", "Styles"]);

        foreach (var parameter in new[] { "Classes", "Styles" })
        {
            await Expect(Parameter(parameter).GetByRole(AriaRole.Textbox, new() { Name = nameof(BitButtonClassStyles.Root), Exact = true })).ToBeVisibleAsync();
            await Expect(Parameter(parameter).GetByRole(AriaRole.Textbox, new() { Name = nameof(BitButtonClassStyles.Icon), Exact = true })).ToBeVisibleAsync();
        }

        var variables = Section(WorkbenchStrings.ComponentCssVariables);

        await Expect(variables.Locator(".variable-name").First).ToContainTextAsync("btn-");
        await Expect(variables.Locator(".group-title")).ToHaveTextAsync(WorkbenchStrings.ComponentThemeVariables);
        await Expect(variables.Locator(".group-title ~ .variable .variable-name").Filter(new() { HasTextRegex = new Regex("^clr-") }).First).ToBeVisibleAsync();
        await Expect(variables.GetByText(WorkbenchStrings.ComponentVariablesHint)).ToBeVisibleAsync();

        var value = await IconButton.EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-btn-sbg').trim()");

        await Expect(Variable("btn-sbg").GetByRole(AriaRole.Textbox, new() { Name = "--bit-btn-sbg", Exact = true })).ToHaveValueAsync(value);
        await Expect(Variable("btn-sbg").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ColorPick, Exact = true })).ToBeVisibleAsync();
        await Expect(Variable("btn-radius").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SuggestShow })).ToBeVisibleAsync();

        var filter = Panel.GetByRole(AriaRole.Searchbox, new() { Name = WorkbenchStrings.ComponentFilter });

        await filter.FillAsync("iconn");

        await Expect(Panel.Locator(".parameter-name")).ToHaveTextAsync([nameof(BitButton.IconName)]);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentInheritedParameters, new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentStyles, new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentCssVariables, new() { Exact = true })).ToHaveCountAsync(0);

        await filter.FillAsync("btn-sbg");

        await Expect(Panel.Locator(".parameter-name")).ToHaveCountAsync(0);
        await Expect(Panel.Locator(".variable-name")).ToHaveTextAsync(["btn-sbg"]);

        await filter.FillAsync("Styles");

        await Expect(Panel.Locator(".parameter-name")).ToHaveTextAsync(["Styles"]);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentStyles, new() { Exact = true })).ToBeVisibleAsync();

        await filter.FillAsync("no such parameter");

        await Expect(Panel.Locator(".parameter-name")).ToHaveCountAsync(0);
        await Expect(Panel.Locator(".variable-name")).ToHaveCountAsync(0);

        await filter.FillAsync(string.Empty);

        await Expect(Panel.GetByText(WorkbenchStrings.ComponentInheritedParameters, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Panel.Locator(".variable-name").First).ToBeVisibleAsync();
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task APublishedCopy_Should_ShowTheComponentWithoutASourceOrAWayToChangeIt(WorkbenchSurface surface)
    {
        LeaveTheProject();

        await PickTheIconButton();

        await Expect(Panel.Locator(".parameter").First).ToBeVisibleAsync();
        await Expect(Panel.Locator(".source")).ToHaveCountAsync(0);
        await Expect(Page.GetByText(WorkbenchStrings.AgentNotConnected)).ToBeVisibleAsync();
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelNote)).ToHaveCountAsync(0);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentTagNotFound)).ToHaveCountAsync(0);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentVariablesHint)).ToHaveCountAsync(0);
        await Expect(Panel.Locator("[role='switch']").First).ToBeDisabledAsync();
        await Expect(Panel.Locator(".parameter input").First).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task DevModeWithoutTheProject_Should_LetNothingChange()
    {
        LeaveTheProject();

        await PickTheIconButton();

        await Expect(Panel.Locator(".source")).ToHaveCountAsync(0);
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelNote)).ToHaveCountAsync(0);
        await Expect(Panel.Locator("[role='switch']").First).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task TheNote_Should_StayDismissedAfterAReloadThatEndsTheMode()
    {
        await PickTheIconButton();

        var note = Panel.GetByText(WorkbenchStrings.ComponentPanelNote);

        await Expect(note).ToBeVisibleAsync();

        await Press(Panel.Locator(".note").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Close, Exact = true }));
        await Expect(note).ToHaveCountAsync(0);

        await Page.ReloadAsync();
        await WaitForViews();
        await Expect(Mode(WorkbenchStrings.ModeBrowse)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", new Regex("."));
        await Expect(Panel).ToHaveCountAsync(0);

        await SetMode(WorkbenchStrings.ModeInspect, "inspect");
        await Press(IconButton);

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
        await Expect(note).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task APickOutsideAnyComponent_Should_SaySo()
    {
        await Inspect(query: "?chrome=false");

        // The page's own padding, outside its tabs and every other component.
        await View().Locator(".theme").ClickAsync(new() { Position = new() { X = 4, Y = 4 } });

        await Expect(Panel.GetByText(WorkbenchStrings.ComponentNotReadable)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".parameter")).ToHaveCountAsync(0);
        await Expect(Panel.Locator(".component-name")).ToHaveCountAsync(0);

        await Press(IconButton);

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentNotReadable)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task APartAComponentDrawsItself_Should_NameThatComponentAndStayReadOnly()
    {
        await Inspect("assistant", "?device=desktop-1536");

        await Press(View().Locator(".model").GetByRole(AriaRole.Combobox));

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync("BitDropdown");
        await Expect(Panel.GetByText(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ComponentDrawnBy, "BitAiModelSelector"))).ToBeVisibleAsync();
        await Expect(Panel.Locator(".source")).ToHaveCountAsync(0);
        await Expect(Panel.Locator("[role='switch']").First).ToBeDisabledAsync();
        await Expect(Panel.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ComponentReset })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ATagThatNoLongerAddsUp_Should_SaySoAndStayReadOnly()
    {
        var file = InTheCopy(ButtonsSection);

        File.WriteAllText(file, File.ReadAllText(file) + Environment.NewLine + "<BitButton>A tag the running code doesn't have yet</BitButton>");

        await PickTheIconButton();

        await Expect(Panel.GetByText(WorkbenchStrings.ComponentTagNotFound)).ToBeVisibleAsync();
        await Expect(Section(WorkbenchStrings.ComponentCssVariables).GetByText(WorkbenchStrings.ComponentVariablesReadOnly)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".source")).ToHaveCountAsync(0);
        await Expect(Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch)).ToBeDisabledAsync();
        await Expect(Variable("btn-sbg").GetByRole(AriaRole.Textbox)).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task ATagThatDisagreesWithTheView_Should_CountAsAnotherTag()
    {
        AddToTheIconButton("Variant=\"BitVariant.Outline\"");

        await PickTheIconButton();

        await Expect(Panel.GetByText(WorkbenchStrings.ComponentTagNotFound)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".source")).ToHaveCountAsync(0);
        await Expect(Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch)).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task StylesCodeSets_Should_ShowTheirCodeInsteadOfTheParts()
    {
        AddToTheIconButton("Styles=\"@customStyles\"");

        await PickTheIconButton();

        await Expect(Parameter("Styles").Locator("code")).ToHaveTextAsync("@customStyles");
        await Expect(Parameter("Styles").GetByRole(AriaRole.Textbox)).ToHaveCountAsync(0);
        await Expect(Parameter("Classes").GetByRole(AriaRole.Textbox).First).ToBeEnabledAsync();
    }

    [TestMethod]
    public async Task AStyleCodeSets_Should_KeepTheCssVariablesReadOnly()
    {
        AddToTheIconButton("Style=\"@customStyle\"");

        await PickTheIconButton();

        await Expect(Section(WorkbenchStrings.ComponentCssVariables).GetByText(WorkbenchStrings.ComponentVariablesReadOnly)).ToBeVisibleAsync();
        await Expect(Variable("btn-sbg").GetByRole(AriaRole.Textbox)).ToBeDisabledAsync();
        await Expect(Variable("btn-radius").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SuggestShow })).ToBeDisabledAsync();
        await Expect(Parameter(nameof(BitButton.Rounded)).GetByRole(AriaRole.Switch)).ToBeEnabledAsync();
    }

    [TestMethod]
    public async Task APress_Should_PickInsteadOfActingOnThePage()
    {
        await Inspect("buildings", "?device=desktop-1536");

        var add = View().GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true });

        await Press(add);
        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
        await Expect(View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);

        await add.FocusAsync();
        await add.PressAsync("Enter");
        await add.PressAsync(" ");
        await Expect(View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);

        await SetMode(WorkbenchStrings.ModeBrowse, null);

        await Press(add);
        await Expect(View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task APickInAView_Should_SelectThatView()
    {
        await OpenWorkbench("theme", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se", Switches = "section=buttons" }, new() { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark, Switches = "section=buttons" }])}");

        var panes = await Page.Locator("iframe[data-pane-id]").EvaluateAllAsync<string[]>("frames => frames.map(f => f.dataset.paneId)");

        await Press(Mode(WorkbenchStrings.ModeInspect));
        await Expect(View(panes[0]).Locator("html")).ToHaveAttributeAsync("data-wb-mode", "inspect");
        await Expect(View(panes[1]).Locator("html")).ToHaveAttributeAsync("data-wb-mode", "inspect");

        await Press(View(panes[1]).GetByLabel(WorkbenchStrings.ThemeIconButton, new() { Exact = true }));

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
        await Expect(Page.Locator(".pane").Nth(1)).ToHaveAttributeAsync("aria-current", "true");
    }

    [TestMethod]
    public async Task AnotherPage_Should_ForgetThePickedComponentAndKeepTheMode()
    {
        await PickTheIconButton();

        await Press(Page.Locator(".navigator-column").GetByRole(AriaRole.Link).Filter(new() { HasText = WorkbenchStrings.ShiftsTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/shifts"));
        await WaitForViews();
        await Expect(View().Locator(".shifts")).ToBeVisibleAsync();
        await Expect(Mode(WorkbenchStrings.ModeInspect)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Panel.GetByText(WorkbenchStrings.ComponentPanelHint)).ToBeVisibleAsync();
        await Expect(Panel.Locator(".component-name")).ToHaveCountAsync(0);

        await OpenTab(WorkbenchModes.ReviewColumn);
        await Expect(Page.Locator(".composer")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AStoreView_Should_BeInspectedAndCommentedInTheScreenItShows()
    {
        await Inspect("buildings", StoreView);

        var screen = View().FrameLocator("iframe.screen-frame");
        var add = screen.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true });

        await Expect(screen.Locator("html")).ToHaveAttributeAsync("data-wb-mode", "inspect");

        await add.HoverAsync();
        await Expect(screen.Locator(".wb-info")).ToContainTextAsync(nameof(BitButton), new() { UseInnerText = true });

        await Press(add);

        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));
        await Expect(Panel.Locator(".parameter").First).ToBeVisibleAsync();
        await Expect(screen.GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);

        await SetMode(WorkbenchStrings.ModeComment, "comment");
        await Expect(screen.Locator("html")).ToHaveAttributeAsync("data-wb-mode", "comment");

        await Press(add);

        await Expect(Page.Locator(".composer")).ToContainTextAsync(nameof(BitButton));
        await Expect(screen.GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);

        await SetMode(WorkbenchStrings.ModeBrowse, null);
        await Expect(screen.Locator("html")).Not.ToHaveAttributeAsync("data-wb-mode", new Regex("."));

        await Press(add);
        await Expect(screen.GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheReviewTab_Should_StartACommentOnEachNewPick()
    {
        await PickTheIconButton();

        await OpenTab(WorkbenchModes.ReviewColumn);

        var composer = Page.Locator(".composer");

        await Expect(composer).ToContainTextAsync(nameof(BitButton));
        await Press(composer.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Cancel, Exact = true }));
        await Expect(composer).ToHaveCountAsync(0);

        await OpenTab(WorkbenchModes.ViewColumn);
        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitButton));

        await OpenTab(WorkbenchModes.ReviewColumn);
        await Expect(Tools.GetByText(WorkbenchStrings.PageStatus, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(composer).ToHaveCountAsync(0);

        await OpenTab(WorkbenchModes.ViewColumn);
        await Press(SectionHeading);
        await Expect(Panel.Locator(".component-name")).ToHaveTextAsync(nameof(BitText));

        await OpenTab(WorkbenchModes.ReviewColumn);
        await Expect(composer).ToContainTextAsync(nameof(BitText));

        var text = $"Make it larger {Guid.NewGuid():N}";

        await composer.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.NewComment }).FillAsync(text);
        await Press(composer.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Send, Exact = true }));

        var threads = await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetThreads(CancellationToken.None), all => all.Any(t => t.Messages[0].Text == text));
        var thread = threads.Single(t => t.Messages[0].Text == text);

        Assert.AreEqual("theme", thread.PageKey);
        Assert.AreEqual(nameof(BitText), thread.Anchor.Component);
        await Expect(composer).ToHaveCountAsync(0);
    }

}
