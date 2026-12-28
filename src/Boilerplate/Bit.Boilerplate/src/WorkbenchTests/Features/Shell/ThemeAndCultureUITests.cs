//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>A view's theme, language and look, whichever way they are changed: from the tools, the shell's own switch or the app's menu in the view.</summary>
[TestClass, TestCategory("UITest")]
public class ThemeAndCultureUITests : WorkbenchPageTest
{
    private const string Persian = "فارسی";

    private static readonly Regex dark = new("dark");

    private async Task OpenTheAppMenu()
    {
        await Press(View().Locator(".persona").First);
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Language, Exact = true })).ToBeVisibleAsync();
    }

    private Task<string> ViewPrimaryColor() => View().Locator("body").EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-clr-pri').trim()");

    private Task<string> ViewBackgroundColor() => View().Locator("body").EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-clr-bg-pri').trim()");

    /// <summary>
    /// The theme's primary color swatch as the screen shows it, as the largest gap between a pixel's red, green and blue: none on a gray
    /// picture. The swatch alone, as on a phone the Tools button floats over the corner of the whole list, outside the view's filter.
    /// </summary>
    private async Task<int> ColorOfThePrimarySwatch()
    {
        var picture = await View().Locator(".swatches .swatch").First.ScreenshotAsync();

        return await Page.EvaluateAsync<int>("""
            async picture => {
                const bytes = Uint8Array.from(atob(picture), character => character.charCodeAt(0));
                const image = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
                const canvas = new OffscreenCanvas(image.width, image.height);
                const context = canvas.getContext('2d');

                context.drawImage(image, 0, 0);

                const { data } = context.getImageData(0, 0, image.width, image.height);
                let most = 0;

                for (let index = 0; index < data.length; index += 4) {
                    most = Math.max(most, Math.abs(data[index] - data[index + 1]), Math.abs(data[index + 1] - data[index + 2]));
                }

                return most;
            }
            """, Convert.ToBase64String(picture));
    }

    [TestMethod]
    public async Task System_Should_MakeTheViewFollowTheDevice()
    {
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        await OpenWorkbench("theme", "?theme=light");

        await Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeSystem, Exact = true }).ClickAsync();

        // System is the default, so the address doesn't name it; the view shows the Workbench's own theme, which follows the
        // device until the shell's switch is used.
        await Expect(Page).Not.ToHaveURLAsync(new Regex("theme="));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", dark);

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", dark);
    }

    [TestMethod]
    public async Task AView_Should_WearTheProjectsTheme()
    {
        await OpenWorkbench("theme");

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", AppThemePresets.Light);
        Assert.AreEqual(AppThemePresets.LightBackground, await ViewBackgroundColor(), ignoreCase: true);

        await OpenWorkbench("theme", "?theme=dark");

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", AppThemePresets.Dark);
        Assert.AreEqual(AppThemePresets.DarkBackground, await ViewBackgroundColor(), ignoreCase: true);

        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await OpenWorkbench("theme", "?theme=system");

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", AppThemePresets.Dark);
    }

    [TestMethod, OnADesktopAndAPhone]
    [TestCategory("Localization")]
    public async Task ALanguage_Should_TranslateTheViewAndTurnItRightToLeft(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.Language }));
        await Press(Page.GetByRole(AriaRole.Option, new() { Name = Persian, Exact = true }));
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?culture=fa-IR$"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.ThemeHeading)), Level = 2 }).First).ToBeVisibleAsync();
        await Expect(Page.Locator("html")).Not.ToHaveAttributeAsync("dir", "rtl");
    }

    //#if (theme != "Material" && theme != "Glass")
    [TestMethod]
    public async Task ACustomColor_Should_BeTypedAndBeTriedOnTheViewOnly()
    {
        await OpenWorkbench("theme");

        var field = Tools.GetByLabel(WorkbenchStrings.CustomColor, new() { Exact = true });
        var before = await ViewPrimaryColor();
        var shell = await Page.Locator("body").EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-clr-pri').trim()");

        await field.FillAsync("#c81e6e");
        await field.BlurAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?accent=c81e6e$"));
        await WaitForTheViewToReloadWith("accent=c81e6e");

        await WorkbenchTestReviewer.WaitFor(ViewPrimaryColor, primary => primary != before);

        Assert.MatchesRegex(new Regex("(?i)c81e6e|rgb\\(200, 30, 110\\)"), await ViewPrimaryColor());
        Assert.AreEqual(shell, await Page.Locator("body").EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-clr-pri').trim()"));

        // What isn't a color takes the theme's own primary back.
        await field.FillAsync("nope");
        await field.BlurAsync();

        await Expect(Page).Not.ToHaveURLAsync(new Regex("accent="));
        await WaitForTheViewToReloadWithout("accent=");

        await WorkbenchTestReviewer.WaitFor(ViewPrimaryColor, primary => primary == before);
    }
    //#endif

    [TestMethod]
    public async Task AColorVision_Should_ChangeTheColorsOnTheScreenUntilTypicalTakesItAway()
    {
        await OpenWorkbench("theme");

        var typical = await ColorOfThePrimarySwatch();

        // Material's primary, #37618E, the least colorful of the design systems' own, reaches 45.
        Assert.IsGreaterThan(40, typical, "The swatch has color to lose.");

        await OpenWorkbench("theme", "?vision=tritanopia");

        Assert.AreNotEqual(typical, await ColorOfThePrimarySwatch());

        await OpenWorkbench("theme", "?vision=achromatopsia");

        Assert.IsLessThanOrEqualTo(2, await ColorOfThePrimarySwatch(), "No color is left.");

        await Tools.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ColorVision }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = WorkbenchStrings.VisionTypical, Exact = true }).ClickAsync();

        await Expect(Page).Not.ToHaveURLAsync(new Regex("vision="));
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("data-wb-vision", new Regex("."));
        await WaitForViews();

        Assert.IsGreaterThan(40, await ColorOfThePrimarySwatch(), "The colors are back.");
    }

    [TestMethod]
    public async Task ReducedMotion_Should_EndTheTransitionsAtOnce()
    {
        // The Theme page shows one tab at a time, and its switches are on the Inputs tab.
        await OpenWorkbench("theme", "?sw-section=inputs");

        Assert.IsGreaterThan(0.01, await LongestTransitionOfASwitch(), "The page's components have transitions to end.");
        Assert.AreEqual(2, await TransitionOfThePagesOwn(), 0.001);

        await OpenWorkbench("theme", "?sw-section=inputs&motion=reduce");

        Assert.IsLessThan(0.001, await LongestTransitionOfASwitch());
        Assert.IsLessThan(0.001, await TransitionOfThePagesOwn());
    }

    [TestMethod]
    public async Task IncreasedContrast_Should_DrawTheStylesOfADeviceThatAsksForIt()
    {
        await OpenWorkbench("theme");

        Assert.AreEqual("0.0625rem", await WidthOfABorder());

        await Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.IncreaseContrast }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("contrast=more"));
        await WaitForTheViewToReloadWith("contrast=more");

        await WorkbenchTestReviewer.WaitFor(WidthOfABorder, width => width == "0.125rem");
    }

    private Task<string> WidthOfABorder() => View().Locator("body").EvaluateAsync<string>("body => getComputedStyle(body).getPropertyValue('--bit-shp-brd-width').trim()");

    private Task<double> LongestTransitionOfASwitch() => View().GetByRole(AriaRole.Switch).First.EvaluateAsync<double>("element => Math.max(...getComputedStyle(element).transitionDuration.split(',').map(parseFloat))");

    /// <summary>How long an element of the page's own, with a transition of 2 seconds, really takes.</summary>
    private Task<double> TransitionOfThePagesOwn() => View().Locator("body").EvaluateAsync<double>("""
        body => {
            const element = document.createElement('div');
            element.style.transition = 'opacity 2s';
            body.append(element);
            const duration = parseFloat(getComputedStyle(element).transitionDuration);
            element.remove();
            return duration;
        }
        """);

    [TestMethod]
    public async Task TheToolsForTextSizeMotionAndVision_Should_ChangeTheViewsLook()
    {
        await OpenWorkbench("theme");

        await Tools.GetByRole(AriaRole.Button, new() { Name = "130%", Exact = true }).ClickAsync();
        await Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.ReduceMotion }).ClickAsync();
        await Tools.GetByRole(AriaRole.Combobox, new() { Name = WorkbenchStrings.ColorVision }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = WorkbenchStrings.VisionProtanopia, Exact = true }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("text=130"));
        await Expect(Page).ToHaveURLAsync(new Regex("motion=reduce"));
        await Expect(Page).ToHaveURLAsync(new Regex("vision=protanopia"));
        await WaitForViews();

        await Expect(View().Locator("html")).ToHaveAttributeAsync("style", new Regex(@"font-size:\s*130%"));
        await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-motion", "reduce");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("data-wb-vision", "protanopia");
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task TheAppsMenu_Should_TurnTheViewDarkAndTranslateItInTheAddressToo()
    {
        await OpenWorkbench("theme");

        await OpenTheAppMenu();
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Light, Exact = true }));

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?theme=dark$"));
        await Expect(Page.Locator("html")).Not.ToHaveAttributeAsync("bit-theme", dark);

        // The view turned dark by itself, so its menu is still open.
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Language, Exact = true }));
        await Press(View().GetByText(Persian, new() { Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("culture=fa-IR"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.ThemeHeading)), Level = 2 }).First).ToBeVisibleAsync();
        await Expect(Page.Locator("html")).Not.ToHaveAttributeAsync("dir", "rtl");
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task TheShellsOwnThemeSwitch_Should_StayAndReachOnlyTheViewsWithoutAThemeOfTheirOwn(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");

        // The header's, which every section shares, on a phone too.
        await Press(Page.Locator("header.shell-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ToggleWorkbenchTheme, Exact = true }));

        // A view on System shows the Workbench's own theme, without a reload.
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
        await Expect(Page).Not.ToHaveURLAsync(new Regex("theme="));

        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
        await Expect(Page.Locator("body")).ToHaveCSSAsync("background-color", new Regex(@"rgb\((\d|[1-5]\d), "));

        // A view set to Light stays light in a dark Workbench.
        await OpenWorkbench("theme");

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", dark);

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ThemeLight, Exact = true }));
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?theme=light$"));
        await WaitForViews();
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", dark);
        await Expect(View().Locator("body")).ToHaveCSSAsync("background-color", new Regex(@"rgb\((2[0-9]{2}), "));
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", dark);
    }
}
