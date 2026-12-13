using System.Runtime.ExceptionServices;

namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// Base for a test that drives the deployed app; the <see cref="IAppOpener"/> a derived class picks is what decides
/// which platform it runs on.
/// </summary>
public abstract class AppTestBase : AppPageTest
{
    private readonly List<Func<Task>> cleanups = [];

    protected abstract IAppOpener AppOpener { get; }

    /// <summary>Undoes what the test started, at the end of exactly this test, the last registered first.</summary>
    public void RegisterForCleanup(Func<Task> cleanup) => cleanups.Add(cleanup);

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.IgnoreHTTPSErrors = false;

        return options;
    }

    /// <summary>A live page of the app; skipped when the platform has no app of the deployment yet.</summary>
    protected async Task<IPage> OpenApp()
    {
        var page = await AppOpener.TryOpen(this);

        if (page is null)
            Assert.Inconclusive($"{AppOpener.GetType().Name}: the deployment has no app on this platform yet (See TestSite in appsettings.json).");

        // A hybrid app's page is in the browser its opener attached to, not in this test's context.
        if (page!.Context != Context)
        {
            await CloseStatusNotices(page);
        }

        return page;
    }

    /// <summary>A hybrid app's WebView serves the app from https://0.0.0.1.</summary>
    protected static bool IsHybrid(IPage page) => new Uri(page.Url).Host.StartsWith("0.0.0.", StringComparison.Ordinal);

    /// <summary>Generous: a first visit includes the WebAssembly boot / bswup precache on a cold cache.</summary>
    protected static async Task WaitUntilInteractive(IPage page)
    {
        await Assertions.Expect(page.Locator("main .main-container").First)
            .ToBeVisibleAsync(new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        await page.WaitForBlazorInteractive();
    }

    /// <summary>
    /// Blazor Auto runs a first visit on the server. Once the browser has stored the WebAssembly app, this reloads the
    /// page, which then runs on it. A page that isn't Blazor Auto is left as it is.
    /// </summary>
    protected static async Task ReloadOnWebAssembly(IPage page)
    {
        var html = await (await page.APIRequest.GetAsync(page.Url)).TextAsync();

        if (html.Contains("\"type\":\"auto\"", StringComparison.Ordinal) is false)
            return;

        // Blazor keeps the hash of the WebAssembly app it downloaded under keys starting with blazor-resource-hash,
        // which tell the next visit to start WebAssembly.
        await page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null,
                                        new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });

        await page.ReloadAsync();
        await WaitUntilInteractive(page);
    }

    /// <summary>
    /// The header's account menu, opened until the app says it is open: a click landing before the app takes over the
    /// prerendered header is swallowed. Told by the button's aria-expanded, not by an entry being visible: on a phone the
    /// menu is a panel that stays rendered while closed, only slid out of view.
    /// </summary>
    protected static async Task OpenAppMenu(IPage page)
    {
        var menuButton = AppMenuUtils.MenuButton(page);

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);

        while (await menuButton.GetAttributeAsync("aria-expanded") != "true")
        {
            await menuButton.ClickAsync();

            try
            {
                await Assertions.Expect(menuButton).ToHaveAttributeAsync("aria-expanded", "true", new() { Timeout = 5_000 });
            }
            catch (PlaywrightException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }
    }

    /// <summary>Opens the header's account menu and clicks the entry named <paramref name="itemName"/>.</summary>
    protected static Task ClickAppMenuItem(IPage page, string itemName) => AppMenuUtils.ClickItem(page, itemName);

    /// <summary>
    /// Signs <paramref name="account"/> in through the app's own sign in page, and signs that session out at the end of
    /// the test: on a live deployment, a session left behind stays signed in. Only that session - other tests sign the
    /// same account in at the same time.
    /// </summary>
    protected async Task SignIn(IPage page, TestSiteAccount account)
    {
        await GoToWhenInteractive(page, PageUrls.SignIn);

        await SignInPanelUtils.FillCredentials(page, account.Email, account.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

        await Expect(page).Not.ToHaveURLAsync(SignInPageUrl);
        await Expect(AppShellPage.AccountMenuButton(page, AppStrings.AccountMenuTitle)).ToHaveCountAsync(0);

        await SignOutAtCleanup(page);
    }

    /// <summary>
    /// A new account made on the app's own sign up page: an address and a password, then the code the deployment mails
    /// to it, read through the global admin's <c>/dev-mcp</c>, on the confirm page it leads to. Not the sign in page,
    /// whose account for a new address keeps no password (See IdentityController.SetUnconfirmedAccountPassword), and the
    /// journeys sign in with it. Deleted at the end of the test.
    /// </summary>
    protected async Task<TestSiteAccount> SignUp(IPage page)
    {
        var mcp = (await TestSiteAccounts.GlobalAdmin()).Mcp;
        var account = TestSiteAccounts.NewAccount();

        RegisterForCleanup(() => TestSiteAccounts.Delete(account));

        await GoToWhenInteractive(page, PageUrls.SignUp);
        await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(account.Email);
        await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(account.Password);

        var mailedBefore = await mcp.HangfireJobIds(account.Email, TestContext.CancellationToken);
        await page.Locator("form").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignUp, Exact = true }).ClickAsync();

        await Expect(page).ToHaveURLAsync(ConfirmPageUrl);
        await page.Locator(".bit-otp-inp").First.WaitForAsync();
        await BitOtpInputUtils.FillOtpInputs(page, await WaitForSixDigit(mcp, account.Email, mailedBefore));

        await Expect(page).Not.ToHaveURLAsync(ConfirmPageUrl);
        await Expect(AppShellPage.AccountMenuButton(page, AppStrings.AccountMenuTitle)).ToHaveCountAsync(0);

        return account;
    }

    /// <summary>The six digit code in the next mail to <paramref name="recipient"/> after <paramref name="sentBefore"/>.</summary>
    protected async Task<string> WaitForSixDigit(McpClient mcp, string recipient, IReadOnlyCollection<string> sentBefore)
    {
        var job = await mcp.WaitForHangfireJob(recipient, sentBefore, TestContext.CancellationToken);
        var code = job.SixDigitInArguments();

        Assert.IsFalse(string.IsNullOrWhiteSpace(code), $"The mail to '{recipient}' had no six digit code: '{job.DecodedArguments()}'.");

        return code!;
    }

    /// <summary>
    /// Answers the app's question for a recent proof, which it asks before a step such as deleting the account unless the
    /// session already has one, with the code it mails. Returns once <paramref name="outcome"/> shows if it didn't ask.
    /// </summary>
    protected async Task AnswerElevatedAccessIfAsked(IPage page, string recipient, IReadOnlyCollection<string> sentBefore, ILocator outcome)
    {
        var prompt = page.Locator(".elevated-access", new() { Has = page.Locator(".bit-otp-inp") });

        await prompt.Or(outcome).First.WaitForAsync();

        if (await prompt.IsVisibleAsync() is false)
            return;

        var mcp = (await TestSiteAccounts.GlobalAdmin()).Mcp;
        await BitOtpInputUtils.FillOtpInputs(prompt, await WaitForSixDigit(mcp, recipient, sentBefore));
    }

    /// <summary>
    /// The browser's session is signed out through the api with the tokens the page keeps; a hybrid app keeps them
    /// natively, out of reach, so it signs out through its own menu before it is closed.
    /// </summary>
    protected async Task SignOutAtCleanup(IPage page)
    {
        if (IsHybrid(page))
        {
            RegisterForCleanup(async () =>
            {
                try
                {
                    await SignOut(page);
                }
                catch (Exception exp) when (exp is PlaywrightException or TimeoutException)
                {
                    TestContext.WriteLine($"The app's session could not be signed out through its menu: {exp.Message}");
                }
            });

            return;
        }

        var tokens = await ReadTokens(page);

        RegisterForCleanup(async () =>
        {
            // The app renews its tokens as it goes, so the newest pair is read at the end when the page is still there.
            // A page that holds none was signed out by the test itself.
            if (page.IsClosed is false)
            {
                try
                {
                    if (await TryReadTokens(page) is not { } current)
                        return;

                    tokens = current;
                }
                catch (PlaywrightException)
                {
                }
            }

            try
            {
                await TestSiteApiClient.SignOut(tokens.AccessToken, tokens.RefreshToken);
            }
            catch (TestSiteApiException exp) when (exp.StatusCode is HttpStatusCode.Unauthorized)
            {
                // The test signed it out itself.
            }
        });
    }

    /// <summary>Signs out through the header's account menu and the dialog that confirms it.</summary>
    protected static async Task SignOut(IPage page)
    {
        await ClickAppMenuItem(page, AppStrings.SignOut);

        await page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut })
                  .GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        await Assertions.Expect(AppShellPage.AccountMenuButton(page, AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
    }

    /// <summary>The tokens the web app keeps: localStorage, or sessionStorage when the user was not remembered.</summary>
    private const string readTokens = """
        () => {
            const read = key => localStorage.getItem(key) ?? sessionStorage.getItem(key);
            const accessToken = read('access_token');
            return accessToken ? { accessToken, refreshToken: read('refresh_token') } : null;
        }
        """;

    /// <summary>The tokens of a session that just signed in, which the app stores a moment later.</summary>
    protected static async Task<(string AccessToken, string? RefreshToken)> ReadTokens(IPage page)
    {
        var tokens = await (await page.WaitForFunctionAsync(readTokens, options: new() { Timeout = 15_000 })).JsonValueAsync<JsonElement>();

        return (tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString());
    }

    /// <summary>The tokens the page holds now, without waiting: null once the app signed out.</summary>
    private static async Task<(string AccessToken, string? RefreshToken)?> TryReadTokens(IPage page)
    {
        var tokens = await page.EvaluateAsync<JsonElement?>(readTokens);

        return tokens is { ValueKind: JsonValueKind.Object } held
            ? (held.GetProperty("accessToken").GetString()!, held.GetProperty("refreshToken").GetString())
            : null;
    }

    /// <summary>
    /// <see cref="PlaywrightPageExtensions.GoToInApp"/> against a deadline: in-app navigation is a message only a
    /// running app is subscribed to, and one posted before a prerendered app boots is dropped silently.
    /// </summary>
    protected static async Task GoToWhenInteractive(IPage page, string path)
    {
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);

        while (true)
        {
            try
            {
                await page.GoToInApp(path);
                return;
            }
            catch (PlaywrightException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }
    }

    protected static Regex SignInPageUrl { get; } = new(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase);

    private static Regex ConfirmPageUrl { get; } = new(Regex.Escape(PageUrls.Confirm), RegexOptions.IgnoreCase);

    /// <summary>Every one runs, whatever an earlier one threw: a session or an account left behind stays on the live deployment.</summary>
    [TestCleanup]
    public async ValueTask AppsCleanup()
    {
        List<Exception> failures = [];

        for (var i = cleanups.Count - 1; i >= 0; i--)
        {
            try
            {
                await cleanups[i]();
            }
            catch (Exception exp)
            {
                failures.Add(exp);
            }
        }

        cleanups.Clear();

        if (failures is [var failure])
            ExceptionDispatchInfo.Throw(failure);

        if (failures.Count > 1)
            throw new AggregateException("More than one cleanup of the test failed.", failures);
    }
}
