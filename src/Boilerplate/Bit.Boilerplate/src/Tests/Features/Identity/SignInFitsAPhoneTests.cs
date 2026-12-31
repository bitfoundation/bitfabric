namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The identity providers' logos on the sign-in page stay visible on their buttons, at rest and hovered, in light and
/// dark: a hovered button fills with the primary color, which is where a logo drawn in the page's text color vanished.
/// On a phone, the sign-in page, the sign-up page and the sign-in popup fit the screen: nothing scrolls sideways but the
/// identity providers' row, the form stays inside its margins, and the providers' buttons stay square in that one row,
/// which stays inside the screen and scrolls sideways when they don't all fit. The hint under the sign-in subtitle opens
/// inside the screen at a tap, and a tap anywhere else or on its button again takes it away.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SignInFitsAPhoneTests : AppPageTest
{
    // The narrowest screen a page has to fit without scrolling sideways (WCAG 2.2, SC 1.4.10).
    private const int phoneWidth = 320, phoneHeight = 640;

    // Every provider the app supports, more than fit on one row of a phone.
    private const int providersCount = 6;

    // WCAG 2.2, SC 1.4.11: the parts of a graphic needed to understand it stand out from what is next to them at 3:1.
    private const double minimumContrast = 3;

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.HasTouch = true;

        return options;
    }

    [TestMethod]
    public async Task SignIn_Should_ShowEveryProvidersLogo_AndFitAPhone()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Authentication:Google:ClientId"] = "not-a-real-client";
            configuration["Authentication:Google:ClientSecret"] = "not-a-real-secret";
            configuration["Authentication:GitHub:ClientId"] = "not-a-real-client";
            configuration["Authentication:GitHub:ClientSecret"] = "not-a-real-secret";
            configuration["Authentication:Twitter:ConsumerKey"] = "not-a-real-key";
            configuration["Authentication:Twitter:ConsumerSecret"] = "not-a-real-secret";
            configuration["Authentication:Facebook:AppId"] = "not-a-real-app";
            configuration["Authentication:Facebook:AppSecret"] = "not-a-real-secret";
            configuration["Authentication:AzureAD:TenantId"] = "00000000-0000-0000-0000-000000000000";
            configuration["Authentication:AzureAD:ClientId"] = "not-a-real-client";
            configuration["Authentication:Keycloak:KeycloakUrl"] = "http://keycloak.invalid/";
            configuration["Authentication:Keycloak:Realm"] = "dev";
        }).Start(TestContext.CancellationToken);

        List<string> problems = [];

        foreach (var colorScheme in (ColorScheme[])[ColorScheme.Light, ColorScheme.Dark])
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = colorScheme });
            await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Page.WaitForBlazorInteractive();

            var buttons = Page.Locator(".external-sign-in-button");
            await Expect(buttons).ToHaveCountAsync(providersCount);

            foreach (var button in await buttons.AllAsync())
            {
                problems.AddRange(await button.EvaluateAsync<string[]>(findFaintLogoScript, new { state = $"{colorScheme} at rest", minimumContrast }));

                await button.HoverAsync();

                problems.AddRange(await button.EvaluateAsync<string[]>(findFaintLogoScript, new { state = $"{colorScheme} hovered", minimumContrast }));
            }
        }

        Assert.IsEmpty(problems, $"In {AppDesignSystems.Current.Name}: {string.Join("; ", problems)}");

        await Page.SetViewportSizeAsync(phoneWidth, phoneHeight);

        foreach (var page in (string[])[PageUrls.SignIn, PageUrls.SignUp])
        {
            await Page.GotoAsync(new Uri(server.WebAppAddress, page).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Page.WaitForBlazorInteractive();

            await AssertFits(page);

            if (page == PageUrls.SignIn)
            {
                await AssertTheHintFollowsATap();
            }
        }

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.Locator("header .app-menu .bit-drm-btn").First.ClickAsync();
        await Page.Locator(".app-menu-callout").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();

        // Only the popup itself: the page under it is not what this test is about.
        await AssertFits("the sign-in popup", scope: "[role=dialog]");
    }

    private async Task AssertFits(string what, string? scope = null)
    {
        await Expect(Page.Locator(".external-sign-in-button")).ToHaveCountAsync(providersCount);

        var problems = await Page.EvaluateAsync<string[]>(findWhatDoesNotFitScript, scope);

        Assert.IsEmpty(problems, $"On {what}, at {phoneWidth}px wide: {string.Join("; ", problems)}");
    }

    private async Task AssertTheHintFollowsATap()
    {
        var button = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.HowToCreateAccount, Exact = true });
        var hint = Page.GetByRole(AriaRole.Tooltip).Filter(new() { HasText = AppStrings.SignInCreatesAccountHint });

        await button.TapAsync();
        await Expect(hint).ToBeVisibleAsync();

        // The margin beside the form, where nothing takes a tap.
        await Page.Touchscreen.TapAsync(2, phoneHeight / 2);
        await Expect(hint).ToBeHiddenAsync();

        await button.TapAsync();
        await Expect(hint).ToBeVisibleAsync();
        await hint.EvaluateAsync("hint => Promise.all(hint.parentElement.getAnimations({ subtree: true }).map(animation => animation.finished))");
        var box = await hint.BoundingBoxAsync();
        Assert.IsTrue(box!.X >= 0 && box.X + box.Width <= phoneWidth, $"The sign-in hint spans {box.X:0}..{box.X + box.Width:0}px of a {phoneWidth}px screen.");

        await button.TapAsync();
        await Expect(hint).ToBeHiddenAsync();
    }

    private const string findWhatDoesNotFitScript = """
        scope => {
            const root = scope ? [...document.querySelectorAll(scope)].find(element => element.querySelector('.external-sign-in-button')) : null;
            if (scope && !root) return [`no ${scope} holds the providers' buttons`];
            const width = document.documentElement.clientWidth;
            const problems = [];

            for (const button of document.querySelectorAll('.external-sign-in-button')) {
                if (button.checkVisibility() === false) continue;
                const box = button.getBoundingClientRect();
                // The row scrolls sideways to the ones past its edge.
                if (button.closest('.providers-row') === null && (box.left < 0 || box.right > width)) problems.push(`${button.title} spans ${Math.round(box.left)}..${Math.round(box.right)}px`);
                if (Math.abs(box.width - box.height) > 1) problems.push(`${button.title} is ${Math.round(box.width)}x${Math.round(box.height)}px`);
            }

            for (const row of (root ?? document).querySelectorAll('.providers-row')) {
                const box = row.getBoundingClientRect();
                if (row.checkVisibility() && (box.left < 0 || box.right > width)) problems.push(`the providers' row spans ${Math.round(box.left)}..${Math.round(box.right)}px`);
            }

            for (const form of (root ?? document).querySelectorAll('form')) {
                const column = form.parentElement.closest('section');
                if (form.checkVisibility() === false || column === null) continue;
                const box = form.getBoundingClientRect(), columnBox = column.getBoundingClientRect();
                if (box.left < columnBox.left - 1 || box.right > columnBox.right + 1) problems.push(`the form spans ${Math.round(box.left)}..${Math.round(box.right)}px, past its column's ${Math.round(columnBox.left)}..${Math.round(columnBox.right)}px`);
            }

            for (const element of root ? [root, ...root.querySelectorAll('*')] : [document.scrollingElement, ...document.querySelectorAll('*')]) {
                if (element.classList.contains('providers-row')) continue;
                const scrolls = element === document.scrollingElement || ['auto', 'scroll'].includes(getComputedStyle(element).overflowX);
                if (scrolls && element.scrollWidth > element.clientWidth + 1) problems.push(`${element.tagName.toLowerCase()}.${[...element.classList].join('.')} scrolls sideways (${element.scrollWidth} > ${element.clientWidth}px)`);
            }

            return problems;
        }
        """;

    /// <summary>
    /// Once the button's transitions end, the contrast of each filled shape of its logo against what the button shows
    /// behind it: its own background over those of the elements it sits on.
    /// </summary>
    private const string findFaintLogoScript = """
        async (button, { state, minimumContrast }) => {
            await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
            await Promise.all(button.getAnimations({ subtree: true }).map(animation => animation.finished));

            const parse = value => {
                const numbers = value.match(/[\d.]+/g)?.map(Number) ?? [0, 0, 0, 0];
                return [numbers[0], numbers[1], numbers[2], numbers.length > 3 ? numbers[3] : 1];
            };
            const over = (top, bottom) => {
                const alpha = top[3] + bottom[3] * (1 - top[3]);
                return [0, 1, 2].map(i => (top[i] * top[3] + bottom[i] * bottom[3] * (1 - top[3])) / (alpha || 1)).concat(alpha);
            };
            const luminance = color => {
                const [r, g, b] = color.slice(0, 3).map(value => {
                    value /= 255;
                    return value <= 0.03928 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4);
                });
                return 0.2126 * r + 0.7152 * g + 0.0722 * b;
            };

            let behind = [0, 0, 0, 0];
            for (let element = button; element && behind[3] < 1; element = element.parentElement) {
                behind = over(behind, parse(getComputedStyle(element).backgroundColor));
            }
            behind = over(behind, [255, 255, 255, 1]);

            const problems = [];
            for (const shape of button.querySelectorAll('svg path')) {
                const fill = getComputedStyle(shape).fill;
                if (fill.startsWith('rgb') === false) continue;

                const [lighter, darker] = [luminance(over(parse(fill), behind)), luminance(behind)].sort((a, b) => b - a);
                const contrast = (lighter + 0.05) / (darker + 0.05);

                if (contrast < minimumContrast) {
                    problems.push(`${button.title}, ${state}: its logo (${fill}) on ${getComputedStyle(button).backgroundColor} is ${contrast.toFixed(2)}:1`);
                    break;
                }
            }
            return problems;
        }
        """;
}
