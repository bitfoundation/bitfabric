namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The questions the account menu opens, with the keyboard alone: Escape closes them, and the focus is back on the menu's
/// button, so the person goes on from there instead of from the top of the page.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheAccountMenusDialogsKeepTheKeyboardTests : AppPageTest
{
    [TestMethod]
    public async Task TheAccountMenusDialogsKeepTheKeyboard()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);

        var menuButton = Page.Locator("header .app-menu .bit-drm-btn").First;

        foreach (var (item, title) in new[] { (AppStrings.SignOut, AppStrings.SignOut), (AppStrings.Lock, AppStrings.LockAccountTitle) })
        {
            // Its role is dialog or alertdialog, which isn't what this is about.
            var question = Page.Locator("[role=dialog], [role=alertdialog]").And(Page.GetByLabel(title, new() { Exact = true }));

            await OpenTheQuestion(menuButton, item, question);

            // A dialog hears Escape only once the focus is in it.
            await Expect(question.Locator(":focus")).ToHaveCountAsync(1);

            await Page.Keyboard.PressAsync("Escape");

            await Expect(question).ToHaveCountAsync(0);
            await Expect(menuButton).ToBeFocusedAsync();
            await Expect(menuButton).ToContainTextAsync(email);
        }
    }

    /// <summary>Opens the menu and one of its questions with Enter, again for as long as the menu closes before that (See <see cref="AppMenuUtils"/>).</summary>
    private async Task OpenTheQuestion(ILocator menuButton, string item, ILocator question)
    {
        var menuItem = Page.Locator(".app-menu-callout").GetByRole(AriaRole.Button, new() { Name = item, Exact = true });
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (true)
        {
            if (await menuButton.GetAttributeAsync("aria-expanded") != "true")
            {
                await menuButton.PressAsync("Enter");
            }

            try
            {
                await menuItem.PressAsync("Enter", new() { Timeout = 5000 });
                await question.WaitForAsync(new() { Timeout = 5000 });
                return;
            }
            catch (TimeoutException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }
    }
}
