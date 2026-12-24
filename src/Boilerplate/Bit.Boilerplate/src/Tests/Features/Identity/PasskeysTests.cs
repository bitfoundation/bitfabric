using Fido2NetLib;
using Fido2NetLib.Objects;
using System.Buffers.Text;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user turns on passwordless sign-in, signs in with her passkey, which gives the step-up as a one-time code's sign-in
/// does, confirms a sensitive change with it instead of a code after a password sign-in, and removes it again, after which the sign-in page stops offering it. Nobody else can remove it. The passkey is
/// a virtual authenticator in chromium.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class PasskeysTests : AppPageTest
{
    [TestMethod]
    public async Task Passkeys()
    {
        if (Browser.BrowserType.Name is not "chromium")
            Assert.Inconclusive("Only chromium has a virtual authenticator to make passkeys with.");

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        await AddVirtualAuthenticator(Page);

        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);
        var userId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);

        // Turning it on adds a way in, which takes the step-up; the magic link she just signed in with has given it.
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.EnablePasswordless }).ClickAsync();

        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.EnablePasswordlessSuccessMessage)).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.DisablePasswordless })).ToBeVisibleAsync();

        // The passkey signs her in, with the step-up given too: starting to move to another e-mail address asks for nothing.
        await SignOut();
        await Page.GoToInApp(PageUrls.SignIn);

        // Not while an admin has her account disabled, though, which the page tells her.
        await SetDisabledOn(server, userId, DateTimeOffset.UtcNow);
        await PasskeyButton.ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.UserDisabled)).ToBeVisibleAsync();
        await SetDisabledOn(server, userId, null);

        await PasskeyButton.ClickAsync();
        await Expect(Page).ToHaveURLAsync(server.WebAppAddress.ToString());
        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync(email);

        await StartMovingToANewEmail();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.SuccessfulSendChangeEmailTokenMessage)).ToBeVisibleAsync();

        // After a password sign-in, the same change asks for the step-up, and takes the passkey instead of a code.
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        await SignOut();
        await new TestUser(userId, email, TestAccountUtils.Password).SignIn(Page, server);
        await AllowAnotherEmailChangeRightAway(server, userId);

        await StartMovingToANewEmail();
        await StepUpPrompt.Locator(".passkey-card").GetByRole(AriaRole.Button, new() { Name = AppStrings.Verify }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.SuccessfulSendChangeEmailTokenMessage)).ToBeVisibleAsync();

        var stepUpCodesMailed = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Count(e => e.IsTo(email) && e.Kind is CapturedEmailKind.ElevatedAccess);
        Assert.AreEqual(0, stepUpCodesMailed, "A step-up code was mailed, though every step-up was given by a sign-in or her passkey.");

        // Nobody else can remove her passkey with its id, which the server hands out to whoever asks to sign in with it.
        byte[] credentialId;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            credentialId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().WebAuthnCredential
                .Where(credential => credential.UserId == userId).Select(credential => credential.Id).SingleAsync(cancellationToken);
        }

        await using (var someoneElsesServer = new AppTestServer())
        {
            // Someone else signs in through the app's api clients, on a server of their own sharing this one's database.
            await someoneElsesServer.Build().Start(cancellationToken);
            await using var someoneElse = someoneElsesServer.CreateAppClient();
            await TestAccountUtils.CreateAndSignIn(someoneElse, cancellationToken);

            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => someoneElse.GetController<IUserController>().DeleteWebAuthnCredential(AssertionFor(credentialId), cancellationToken));
        }

        Assert.AreEqual(1, await CountPasskeys(server, userId), "Someone else removed her passkey.");

        // She removes it with the passkey itself, which needs no code, and it is gone from the server and from this browser.
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Passwordless, Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.DisablePasswordless }).ClickAsync();

        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.DisablePasswordlessSuccessMessage)).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.EnablePasswordless })).ToBeVisibleAsync();
        Assert.AreEqual(0, await CountPasskeys(server, userId), "The passkey stays on the server, a way in that no page lists.");

        await SignOut();
        await Page.GoToInApp(PageUrls.SignIn);

        var passkeysThisBrowserKnows = await Page.EvaluateAsync<string?>("() => localStorage.getItem('bit-webauthn')");
        Assert.DoesNotContain(userId.ToString(), passkeysThisBrowserKnows ?? "", "The sign-in page keeps offering a passkey the server deleted.");
        await Expect(PasskeyButton).ToBeHiddenAsync();
    }

    /// <summary>Starts moving the account to another e-mail address from the settings' Email tab, a change that takes the step-up.</summary>
    private async Task StartMovingToANewEmail()
    {
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Email, Exact = true }).ClickAsync();
        await Page.GetByPlaceholder(AppStrings.NewEmailPlaceholder).FillEnsuringStable(MagicLinkSignInUtils.NewTestEmail());
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();
    }

    /// <summary>A code for a new address can't be asked for again right away; the test clears that wait.</summary>
    private async Task AllowAnotherEmailChangeRightAway(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailTokenRequestedOn, (DateTimeOffset?)null), TestContext.CancellationToken);
    }

    private async Task SetDisabledOn(AppTestServer server, Guid userId, DateTimeOffset? disabledOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.DisabledOn, disabledOn), TestContext.CancellationToken);
    }

    /// <summary>The sign-in page's passkey button, an icon only, shown once the browser knows of a passkey.</summary>
    private ILocator PasskeyButton => Page.Locator("button:has(.bit-icon--Fingerprint)");

    /// <summary>The dialog that asks for the step-up code, or the passkey.</summary>
    private ILocator StepUpPrompt => Page.Locator(".bit-mdl", new() { Has = Page.Locator(".elevated-access") });

    /// <summary>
    /// A virtual platform authenticator on the page, which confirms the user's presence and verification by itself, so
    /// both ceremonies run without a device or a gesture.
    /// </summary>
    private static async Task AddVirtualAuthenticator(IPage page)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);

        await cdp.SendAsync("WebAuthn.enable");
        await cdp.SendAsync("WebAuthn.addVirtualAuthenticator", new Dictionary<string, object>
        {
            ["options"] = new Dictionary<string, object>
            {
                ["protocol"] = "ctap2",
                ["transport"] = "internal",
                ["hasResidentKey"] = true,
                ["hasUserVerification"] = true,
                ["isUserVerified"] = true,
                ["automaticPresenceSimulation"] = true,
            }
        });
    }

    /// <summary>What a browser sends to remove a passkey, naming <paramref name="credentialId"/>.</summary>
    private static JsonElement AssertionFor(byte[] credentialId)
    {
        var assertion = new AuthenticatorAssertionRawResponse
        {
            Id = Base64Url.EncodeToString(credentialId),
            RawId = credentialId,
            Type = PublicKeyCredentialType.PublicKey,
            ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = [], ClientDataJson = [], Signature = [] }
        };

        return JsonSerializer.SerializeToElement(assertion, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private async Task<int> CountPasskeys(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().WebAuthnCredential.CountAsync(credential => credential.UserId == userId, TestContext.CancellationToken);
    }

    private async Task SignOut()
    {
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);

        // The confirmation's button has the menu item's name, so it is looked for in the confirmation.
        await Page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut }).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        // Signed out, the account menu's button shows its signed-out icon in place of the user's picture.
        await Expect(Page.Locator("header .app-menu .menu-icon")).ToBeVisibleAsync();
    }
}
