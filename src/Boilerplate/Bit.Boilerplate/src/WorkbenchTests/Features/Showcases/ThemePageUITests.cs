//+:cnd:noEmit
//#if (IsInsideProjectTemplate == true)
using Boilerplate.Workbench.Components.Pages.Showcases.Theme;
using Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;
//#endif

namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>
/// The theme page in a view: its tabs, one section at a time, every token family with its values, the design systems' table,
/// the forced states, the Section and Density switches, and each overlay opened by its switch.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ThemePageUITests : ShowcaseUITest
{
    private const string PageKey = "theme";

    /// <summary>The tabs of the demo's categories of components, in their order.</summary>
    private static readonly string[] componentTabs =
    [
        WorkbenchStrings.ThemeButtons, WorkbenchStrings.ThemeInputs, WorkbenchStrings.ThemePickers, WorkbenchStrings.ThemeLayouts, WorkbenchStrings.ThemeLists,
        WorkbenchStrings.ThemeNavigation, WorkbenchStrings.ThemeNotifications, WorkbenchStrings.ThemeProgressSection, WorkbenchStrings.ThemeSurfaces,
        WorkbenchStrings.ThemeUtilities, WorkbenchStrings.ThemeExtras, WorkbenchStrings.ThemeAi, WorkbenchStrings.ThemeTheming
    ];

    private ILocator Section(string heading) => View().Locator("section").Filter(new() { Has = View().GetByRole(AriaRole.Heading, new() { Name = heading, Level = 2, Exact = true }) });

    private ILocator Tab(string name) => View().GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private ILocator Component(string name) => View().Locator(".component").Filter(new() { Has = View().GetByRole(AriaRole.Heading, new() { Name = name, Level = 3, Exact = true }) });

    private ILocator StateOf(string component, string state) => Component(component).Locator(".state").Filter(new() { Has = View().GetByText(state, new() { Exact = true }) });

    private ILocator Swatch(string token) => View().Locator(".swatch-cell").Filter(new() { Has = View().GetByText(token, new() { Exact = true }) });

    private ILocator Overlays => Section(WorkbenchStrings.ThemeOverlays);

    private ILocator TheDialog => View().GetByRole(AriaRole.Dialog, new() { Name = WorkbenchStrings.ThemeDialogTitle });

    private ILocator ThePanel => View().Locator(".bit-pnl").GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeOverlayPanel, Exact = true });

    private ILocator TheOverlaysCalendar => OpenPopups.GetByRole(AriaRole.Dialog);

    private ILocator TheOverlaysMenu => OpenPopups.GetByRole(AriaRole.Button, new() { Name = AppStrings.Edit, Exact = true });

    private ILocator TheMessageBox => View().GetByRole(AriaRole.Dialog, new() { Name = AppStrings.Error, Exact = true });

    private Task<string> ValueOf(string token) => Swatch(token).Locator(".value").InnerTextAsync();

    /// <summary>Presses the page's tab and waits for its section, which has the tab's name as its heading.</summary>
    private async Task ShowTab(string name)
    {
        await Press(Tab(name));

        await Expect(Section(name)).ToBeVisibleAsync();
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ASearchBoxsText_Should_SitInTheMiddleOfItsFieldInEveryDesignSystem(WorkbenchSurface surface)
    {
        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            await OpenPreview(PageKey, $"?sw-section=inputs&design={design}&theme=light");

            var input = Page.Locator(".component").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = "BitSearchBox", Level = 3, Exact = true }) })
                            .Locator(".state").Filter(new() { Has = Page.GetByText(WorkbenchStrings.ThemeStateEmpty, new() { Exact = true }) })
                            .GetByRole(AriaRole.Searchbox);

            Assert.AreEqual("same", await input.EvaluateAsync<string>("input => { const style = getComputedStyle(input); return style.paddingTop === style.paddingBottom ? 'same' : `${style.paddingTop} above, ${style.paddingBottom} below`; }"),
                            $"In {design}, the search box pads its text unevenly.");
        }
    }

    /// <summary>A browser as old as iOS 15's Safari, which has no <c>color-mix()</c>: a button keeps its plain fill while it is hovered, pressed or disabled.</summary>
    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ABrowserWithoutColorMix_Should_StillDrawEachButtonAndTheFocusRing(WorkbenchSurface surface)
    {
        await Page.RouteAsync(new Regex(@"\.css(\?|$)"), async route =>
        {
            var styles = await route.FetchAsync();
            await route.FulfillAsync(new() { Response = styles, Body = (await styles.TextAsync()).Replace("color-mix(", "no-mix(", StringComparison.Ordinal) });
        });

        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            await OpenPreview(PageKey, $"?sw-section=buttons&design={design}&theme=light");

            foreach (var token in (string[])["pri-hover", "pri-active", "pri-dis", "pri-focus", "wrn-hover", "err-active", "bg-overlay"])
            {
                var isDrawn = await Page.EvaluateAsync<bool>("""
                    token => {
                        const box = document.body.appendChild(document.createElement('div'));
                        box.style.backgroundColor = `var(--bit-clr-${token})`;
                        const color = getComputedStyle(box).backgroundColor;
                        box.remove();
                        return color !== 'rgba(0, 0, 0, 0)';
                    }
                    """, token);
                Assert.IsTrue(isDrawn, $"In {design}, {token} is no color.");
            }

            var button = Page.Locator(".component").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = $"BitButton · {BitVariant.Fill}", Level = 3, Exact = true }) })
                             .Locator(".state").Filter(new() { Has = Page.GetByText(WorkbenchStrings.ThemeStatePressed, new() { Exact = true }) })
                             .GetByRole(AriaRole.Button);
            Assert.AreNotEqual("rgba(0, 0, 0, 0)", await button.EvaluateAsync<string>("button => getComputedStyle(button).backgroundColor"), $"In {design}, a pressed button has no fill.");
        }
    }

    [TestMethod]
    public async Task TheColors_Should_ShowEveryTokensValueAsTheViewsAccentAndThemeChange()
    {
        await OpenWorkbench(PageKey, "?accent=ff0000");

        var colors = Section(WorkbenchStrings.ThemeColors);

        await WorkbenchTestReviewer.WaitFor(() => colors.Locator(".value").AllInnerTextsAsync(), values => values.Count > 0 && values.All(value => value.Length > 0));

        //#if (theme != "Material" && theme != "Glass")
        // Material and Glass keep their seed's scheme for a color the accent switcher doesn't offer.
        await Expect(Swatch("--bit-clr-pri").Locator(".value")).ToHaveTextAsync(new Regex("^#ff0000|^rgb\\(255, 0, 0\\)", RegexOptions.IgnoreCase));
        //#endif

        var light = await ValueOf("--bit-clr-bg-pri");

        await UseTheTools(WorkbenchStrings.ThemeDark);

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await WorkbenchTestReviewer.WaitFor(() => ValueOf("--bit-clr-bg-pri"), dark => dark.Length > 0 && dark != light);
    }

    [TestMethod]
    public async Task TheTabs_Should_ShowOneSectionAtATimeAndFollowTheAddress()
    {
        await OpenWorkbench(PageKey);

        await Expect(Tab(WorkbenchStrings.ThemeColors)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(View().Locator("section.theme-section")).ToHaveCountAsync(1);

        await ShowTab(WorkbenchStrings.ThemeButtons);

        await Expect(Tab(WorkbenchStrings.ThemeButtons)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Section(WorkbenchStrings.ThemeColors)).ToHaveCountAsync(0);
        await Expect(View().Locator("section.theme-section")).ToHaveCountAsync(1);
        await Expect(Page).ToHaveURLAsync(new Regex("sw-section=buttons"));

        await ShowTab(WorkbenchStrings.ThemeColors);

        await Expect(Page).Not.ToHaveURLAsync(new Regex("sw-section"));
        await ExpectNoSidewaysScroll();

        await OpenWorkbench(PageKey, "?sw-section=pickers");

        await Expect(Section(WorkbenchStrings.ThemePickers)).ToBeVisibleAsync();
        await Expect(Tab(WorkbenchStrings.ThemePickers)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Section(WorkbenchStrings.ThemeColors)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task EveryTokenTab_Should_ReadItsValuesAsTheBrowserResolvesThem()
    {
        await OpenWorkbench(PageKey, "?sw-section=typography");

        await Expect(Section(WorkbenchStrings.ThemeTypography).Locator(".type-row").First).ToBeVisibleAsync();

        await ShowTab(WorkbenchStrings.ThemeShape);
        await Expect(Section(WorkbenchStrings.ThemeShape).Locator(".radius-box").First).ToBeVisibleAsync();

        // A shadow, a size the density scales, a duration and a breakpoint each read as the browser resolves them.
        await ShowTab(WorkbenchStrings.ThemeShadows);
        await WorkbenchTestReviewer.WaitFor(() => Section(WorkbenchStrings.ThemeShadows).Locator(".value").AllInnerTextsAsync(), values => values.Count > 0 && values.All(value => value.Length > 0));

        await ShowTab(WorkbenchStrings.ThemeSizes);
        await Expect(Section(WorkbenchStrings.ThemeSizes).Locator(".value").First).ToHaveTextAsync(new Regex(@"^\d+(\.\d+)?px$"));

        await ShowTab(WorkbenchStrings.ThemeMotion);
        await Expect(Section(WorkbenchStrings.ThemeMotion).Locator(".value").First).ToHaveTextAsync(new Regex(@"\d+(ms|s)$"));

        await ShowTab(WorkbenchStrings.ThemeLayers);
        await Expect(Section(WorkbenchStrings.ThemeLayers).Locator(".breakpoint .value").Last).ToHaveTextAsync(new Regex(@"\d"));

        await ExpectNoSidewaysScroll();
    }

    [TestMethod]
    public async Task TheDensitySwitch_Should_ScaleTheSizes()
    {
        const string size = "--bit-siz-sel-md"; // Glass keeps a control's height whatever the density.

        var sizes = Section(WorkbenchStrings.ThemeSizes);

        async Task<double> Size() => double.Parse((await sizes.Locator(".size-row").Filter(new() { HasText = size["--bit-".Length..] }).Locator(".value").InnerTextAsync()).TrimEnd('p', 'x'), CultureInfo.InvariantCulture);

        await OpenWorkbench(PageKey, "?sw-section=sizes");

        await WorkbenchTestReviewer.WaitFor(() => sizes.Locator(".value").First.InnerTextAsync(), value => value.Length > 0);
        var normal = await Size();

        await OpenWorkbench(PageKey, "?sw-section=sizes&sw-density=compact");

        await WorkbenchTestReviewer.WaitFor(() => sizes.Locator(".value").First.InnerTextAsync(), value => value.Length > 0);
        Assert.IsLessThan(normal, await Size());
    }

    //#if (IsInsideProjectTemplate == true)
    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task ACornerSetting_Should_ReachEachPartItIsFor(WorkbenchSurface surface)
    {
        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            foreach (var (section, token, components) in new[]
            {
                ("buttons", "button", (string[])["BitActionButton", $"BitButton · {BitVariant.Fill}", "BitButtonGroup", "BitToggleButton"]),
                ("inputs", "control", ["BitDropdown", "BitOtpInput", "BitTagsInput", "BitTextField"]),
                ("surfaces", "surface", ["BitCard"])
            })
            {
                await OpenPreview(PageKey, $"?sw-section={section}&design={design}&theme=light");
                await Page.AddStyleTagAsync(new() { Content = $":root[bit-theme] {{ --bit-shp-radius-{token}: 3px; }} * {{ transition: none !important; }}" });

                foreach (var component in components)
                {
                    var corners = await Page.Locator(".component").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = component, Level = 3, Exact = true }) })
                                            .EvaluateAsync<string[]>("component => [...component.querySelectorAll('.state *')].map(part => getComputedStyle(part).borderTopLeftRadius)");
                    Assert.Contains("3px", corners, $"In {design}, {component} keeps its corners whatever --bit-shp-radius-{token} says.");
                }
            }
        }
    }

    [TestMethod]
    public async Task TheDesignSystemsTab_Should_FitAndWriteTheirNamesInLatinDigitsInPersian()
    {
        await OpenWorkbench(PageKey, "?sw-section=design-systems");

        await Expect(View().GetByRole(AriaRole.Table, new() { Name = WorkbenchStrings.ThemeDesignSystemsTable }).GetByRole(AriaRole.Rowheader).First).ToBeVisibleAsync();

        await ExpectNoSidewaysScroll();

        // Persian's face of Persian digits would draw "Fluent 2" as "Fluent ۲".
        await OpenWorkbench(PageKey, "?sw-section=design-systems&culture=fa-IR");

        var name = View().GetByRole(AriaRole.Heading, new() { Name = AppDesignSystems.Current.Name, Level = 3, Exact = true });
        Assert.DoesNotContain("FD Digits", await name.EvaluateAsync<string>("element => getComputedStyle(element).fontFamily"));
    }

    [TestMethod]
    public async Task AStatus_Should_OpenItsComponentOnItsTab()
    {
        await OpenWorkbench(PageKey, "?sw-section=design-systems");

        var row = View().GetByRole(AriaRole.Row).Filter(new() { Has = View().GetByRole(AriaRole.Rowheader, new() { Name = "BitDatePicker", Exact = true }) });

        await Press(row.GetByRole(AriaRole.Button).First);

        await Expect(Tab(WorkbenchStrings.ThemePickers)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Component("BitDatePicker")).ToBeInViewportAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("sw-component=bitdatepicker"));
        await Expect(Page).ToHaveURLAsync(new Regex("sw-section=pickers"));

        await ShowTab(WorkbenchStrings.ThemeButtons);

        await Expect(Page).Not.ToHaveURLAsync(new Regex("sw-component"));
    }

    [TestMethod]
    public async Task EveryRowOfTheDesignSystemsTab_Should_HaveItsComponentOnItsTab()
    {
        await OpenWorkbench(PageKey);

        var tabs = WorkbenchPageCatalog.Find(PageKey)!.Switches.Single(s => s.Key == ThemePage.SectionSwitch).Options;

        foreach (var group in DesignSystemCompleteness.Components.GroupBy(row => row.Section))
        {
            await ShowTab(WorkbenchStrings.ResourceManager.GetString(tabs.Single(tab => tab.Value == group.Key).TextKey, CultureInfo.InvariantCulture)!);

            foreach (var row in group)
            {
                await Expect(View().Locator(".component > h3, .state-name").GetByText(row.Name, new() { Exact = true })).ToHaveCountAsync(1);
            }
        }
    }
    //#endif

    [TestMethod]
    public async Task EveryForcedState_Should_ReachItsComponentAndChangeItsLook()
    {
        await OpenWorkbench(PageKey, "?sw-section=buttons");

        await Expect(View().Locator(".state-sample[data-wb-state]").First).ToBeVisibleAsync();

        const string look = "element => { const style = getComputedStyle(element); return [style.backgroundColor, style.borderColor, style.color, style.boxShadow, style.outlineStyle].join('|'); }";

        var fill = $"BitButton · {BitVariant.Fill}";
        var original = await StateOf(fill, WorkbenchStrings.ThemeStateDefault).GetByRole(AriaRole.Button).EvaluateAsync<string>(look);

        foreach (var state in new[] { WorkbenchStrings.ThemeStateHover, WorkbenchStrings.ThemeStatePressed })
        {
            await WorkbenchTestReviewer.WaitFor(() => StateOf(fill, state).Locator("button").EvaluateAsync<string>(look), forced => forced != original);
        }

        const string missingStates = """
            body => [...body.querySelectorAll('.state-sample[data-wb-state]')]
                .filter(sample => sample.querySelector(`[data-wb-pseudo~="${sample.dataset.wbState}"]`) === null)
                .map(sample => `${sample.closest('.component')?.querySelector('h3')?.textContent}: ${sample.dataset.wbState}`)
            """;

        // Each tab's samples are forced as the tab is shown.
        foreach (var tab in componentTabs)
        {
            await ShowTab(tab);

            await WorkbenchTestReviewer.WaitFor(() => View().Locator("body").EvaluateAsync<string[]>(missingStates), missing => missing.Length == 0);
        }
    }

    [TestMethod]
    public async Task AForcedSample_Should_NotBeUsableButADefaultOneShould()
    {
        await OpenWorkbench(PageKey, "?sw-section=inputs");

        await Expect(Component("BitToggle").Locator(".state-sample[data-wb-state]").First).ToHaveAttributeAsync("inert", string.Empty);
        await Expect(StateOf("BitToggle", WorkbenchStrings.ThemeStateOff).Locator(".state-sample")).Not.ToHaveAttributeAsync("inert", string.Empty);

        var toggle = StateOf("BitToggle", WorkbenchStrings.ThemeStateOff).GetByRole(AriaRole.Switch);

        await Expect(toggle).Not.ToBeCheckedAsync();
        await Press(toggle);
        await Expect(toggle).ToBeCheckedAsync();

        var checkbox = StateOf("BitCheckbox", WorkbenchStrings.ThemeStateUnchecked).GetByRole(AriaRole.Checkbox);

        await Press(StateOf("BitCheckbox", WorkbenchStrings.ThemeStateUnchecked).Locator("label"));
        await Expect(checkbox).ToBeCheckedAsync();
    }

    [TestMethod]
    public async Task EachOverlaySwitch_Should_OpenItsOverlayInSightAndNoneShouldOpenWithoutOne()
    {
        await OpenWorkbench(PageKey, "?sw-section=overlays");

        await Expect(TheDialog).ToHaveCountAsync(0);
        await Expect(ThePanel).Not.ToBeInViewportAsync();
        await Expect(OpenPopups.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);
        await Expect(TheOverlaysMenu).Not.ToBeVisibleAsync();
        await Expect(View().GetByRole(AriaRole.Status, new() { Name = WorkbenchStrings.ThemeSuccess, Exact = true })).ToHaveCountAsync(0);

        // A list, a calendar, a menu or a callout opens in place, so the page opens on the overlays' tab with its field in sight.
        await OpenWorkbench(PageKey, "?sw-overlay=dropdown");

        await Expect(VisibleOption(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ThemeOption, 1))).ToBeInViewportAsync();
        await Expect(Overlays.GetByRole(AriaRole.Combobox).First).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=date");

        await Expect(TheOverlaysCalendar).ToBeInViewportAsync();
        await Expect(Overlays.GetByRole(AriaRole.Combobox).Nth(1)).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-section=buttons&sw-overlay=menu");

        await Expect(Tab(WorkbenchStrings.ThemeOverlays)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(TheOverlaysMenu).ToBeInViewportAsync();
        await Expect(Overlays.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeActions, Exact = true })).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=callout");

        await Expect(View().GetByText(WorkbenchStrings.ThemeOverlaysOrdersBefore1000Arrive).Locator("visible=true").First).ToBeInViewportAsync();
        await Expect(Overlays.GetByRole(AriaRole.Button, new() { Name = "Callout", Exact = true })).ToBeInViewportAsync();

        // A dialog, a modal, a panel or a snack bar opens over the tab the Section switch picked.
        await OpenWorkbench(PageKey, "?sw-section=buttons&sw-overlay=dialog");

        await Expect(Section(WorkbenchStrings.ThemeButtons)).ToBeVisibleAsync();
        await Expect(TheDialog).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=modal");

        await Expect(View().GetByText(WorkbenchStrings.ThemeTheNewNameShowsOn)).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=panel");

        await Expect(ThePanel).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=message-box");

        await Expect(TheMessageBox).ToBeInViewportAsync();

        await OpenWorkbench(PageKey, "?sw-overlay=snackbar");

        foreach (var kind in new[] { WorkbenchStrings.ThemeSuccess, WorkbenchStrings.ThemeWarning, WorkbenchStrings.ThemeError })
        {
            await Expect(View().GetByRole(AriaRole.Status, new() { Name = kind, Exact = true })).ToBeInViewportAsync();
        }
    }

    [TestMethod]
    public async Task TheOverlaySwitchInTheTools_Should_OpenItAndNoneShouldCloseIt()
    {
        await OpenWorkbench(PageKey);

        await UseTheTools(WorkbenchStrings.ThemeOverlayDialog);

        await Expect(Page).ToHaveURLAsync(new Regex("sw-overlay=dialog"));
        await Expect(TheDialog).ToBeVisibleAsync();

        await UseTheTools(WorkbenchStrings.ThemeOverlayNone);

        await Expect(Page).Not.ToHaveURLAsync(new Regex("sw-overlay"));
        await Expect(TheDialog).ToHaveCountAsync(0);
    }
}
