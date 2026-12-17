namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Several accounts on one browser, from the header's menu: signing in or confirming another account keeps the one
/// signed in, switching between them changes every tab, a wrong password keeps the session, signing out of all ends every
/// session, and an account locked behind a PIN opens only with it. The api's side of it is <see cref="DeviceAccountsApiTests"/>.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class DeviceAccountsTests : AppPageTest
{
    [TestMethod]
    public async Task DeviceAccounts()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var firstEmail = MagicLinkSignInUtils.NewTestEmail();
        var secondEmail = MagicLinkSignInUtils.NewTestEmail();
        var thirdEmail = MagicLinkSignInUtils.NewTestEmail();

        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, firstEmail, cancellationToken);

        var otherTab = await Context.NewPageAsync();
        await otherTab.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(SignedInAs(otherTab)).ToContainTextAsync(firstEmail);

        // Signing in as somebody else keeps the first account signed in, and the other tab follows.
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, secondEmail, cancellationToken);
        await Expect(SignedInAs(Page)).ToContainTextAsync(secondEmail);
        await Expect(SignedInAs(otherTab)).ToContainTextAsync(secondEmail);
        Assert.AreEqual(1, await CountSessions(server, firstEmail));

        // Switching back from the menu changes every tab.
        await AppMenuUtils.ClickItem(Page, callout => callout.Locator(".account-button", new() { HasText = firstEmail }));
        await Expect(SignedInAs(Page)).ToContainTextAsync(firstEmail);
        await Expect(SignedInAs(otherTab)).ToContainTextAsync(firstEmail);

        // A wrong password typed while signed in is refused and keeps her session.
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        var emailAccepted = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });
        await Page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(firstEmail, until: () => emailAccepted.IsEnabledAsync());
        await Page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable("not-the-password");
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.InvalidUserCredentials).First).ToBeVisibleAsync();

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(SignedInAs(Page)).ToContainTextAsync(firstEmail);
        Assert.AreEqual(1, await CountSessions(server, firstEmail));

        // Confirming a new account from the link mailed to it adds it next to the one signed in.
        await MagicLinkSignInUtils.RequestMagicLinkAndOtp(Page, server.WebAppAddress, thirdEmail);
        var (confirmUrl, _) = await MagicLinkSignInUtils.ReadConfirmationEmail(server, thirdEmail, cancellationToken);
        await Page.GotoAsync(confirmUrl);
        await Expect(SignedInAs(Page)).ToContainTextAsync(thirdEmail);
        Assert.AreEqual(1, await CountSessions(server, firstEmail));

        // Signing out of all accounts ends every account's session, the inactive ones' too, in every tab.
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);
        await Page.GetByText(AppStrings.SignOutOfAllAccounts).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut }).Last.ClickAsync();

        await Expect(Page.Locator("header .app-menu .bit-drm-btn").First).Not.ToContainTextAsync(thirdEmail);
        await Expect(otherTab.Locator("header .app-menu .bit-drm-btn").First).Not.ToContainTextAsync(thirdEmail);

        foreach (var email in (string[])[firstEmail, secondEmail, thirdEmail])
        {
            Assert.AreEqual(0, await CountSessions(server, email), $"{email} is still signed in.");
        }

        // Locking an account sets its PIN, with no step-up code right after a sign-in with a one-time code, and leaves it
        // signed in but out of reach...
        const string pin = "12ab34cd";
        var lockedEmail = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, lockedEmail, cancellationToken);

        await AppMenuUtils.ClickItem(Page, AppStrings.Lock);
        var lockDialog = Page.Locator(".bit-mdl", new() { HasText = AppStrings.LockAccountTitle });
        await BitOtpInputUtils.FillOtpInputs(lockDialog.Locator(".bit-otp", new() { HasText = AppStrings.NewPin }), pin);
        await BitOtpInputUtils.FillOtpInputs(lockDialog.Locator(".bit-otp", new() { HasText = AppStrings.RepeatPin }), pin);

        await Expect(Page.Locator("header .app-menu .bit-drm-btn").First).Not.ToContainTextAsync(lockedEmail);
        Assert.AreEqual(1, await CountSessions(server, lockedEmail), "Locking isn't signing out.");
        Assert.DoesNotContain(e => e.IsTo(lockedEmail) && e.Kind is CapturedEmailKind.ElevatedAccess, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured,
            "Locking asked for a step-up code right after a sign-in with a one-time code.");

        // ...until the PIN opens it from the menu: a wrong one doesn't, the right one does.
        await AppMenuUtils.ClickItem(Page, callout => callout.Locator(".account-button", new() { HasText = lockedEmail }));
        var unlockDialog = Page.Locator(".bit-mdl", new() { HasText = AppStrings.EnterPinTitle });

        await BitOtpInputUtils.FillOtpInputs(unlockDialog, "87654321");
        await Expect(unlockDialog.Locator(".bit-otp-dsc")).Not.ToBeEmptyAsync();
        await Expect(unlockDialog).ToBeVisibleAsync();

        await BitOtpInputUtils.FillOtpInputs(unlockDialog, pin);
        await Expect(unlockDialog).ToBeHiddenAsync();
        await Expect(SignedInAs(Page)).ToContainTextAsync(lockedEmail);

        // Locking it again doesn't ask for a new PIN.
        await AppMenuUtils.ClickItem(Page, AppStrings.Lock);
        await Expect(Page.Locator("header .app-menu .bit-drm-btn").First).Not.ToContainTextAsync(lockedEmail);
        await Expect(lockDialog).ToBeHiddenAsync();
    }

    /// <summary>The header's persona, which shows who is signed in.</summary>
    private static ILocator SignedInAs(IPage page) => page.Locator(".bit-prs.persona").First;

    private async Task<int> CountSessions(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var normalizedEmail = email.ToUpperInvariant();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
            .CountAsync(us => us.User!.NormalizedEmail == normalizedEmail, TestContext.CancellationToken);
    }
}
