namespace Boilerplate.Tests.Features.Identity;

/// <summary>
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

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.HasTouch = true;

        return options;
    }

    [TestMethod]
    public async Task SignIn_Should_FitAPhone()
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
            configuration["KEYCLOAK_HTTP"] = "http://keycloak.invalid/";
            configuration["Authentication:Keycloak:Realm"] = "dev";
        }).Start(TestContext.CancellationToken);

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
}
