using System.Net.Http.Json;
using Boilerplate.Server.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user who signed up with a mailed code has no password, so "forgot password" is how she sets her first one. She
/// changes it later in the settings, and the password she replaced stops working. A reset asked for from another site's
/// origin sends nothing and costs her nothing. The "forgot password" link takes the address she typed on the sign-in page,
/// and a code that runs out before she uses it brings her back to the code, with Resend beside it.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class PasswordResetAndChangeTests : AppPageTest
{
    private const string FirstPassword = "first-Password-1";
    private const string SecondPassword = "second-Password-2";

    [TestMethod]
    public async Task PasswordResetAndChange()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);
        await SignOut();

        // A reset asked for in her name from another site's origin is refused, and nothing is mailed. Nor does it use up
        // her wait before the next code, which the reset below shows.
        using (var httpClient = server.CreateRawHttpClient())
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Identity/SendResetPasswordToken") { Content = JsonContent.Create(new { Email = email }) };
            request.Headers.Add("X-Origin", "https://evil.example");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.DoesNotContain(e => e.IsTo(email) && e.Kind is CapturedEmailKind.ResetPassword, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured);

        // She sets her first password from the sign-in page's "forgot password" link, with the code mailed to her.
        await Page.GoToInApp(PageUrls.SignIn);
        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.ForgotPasswordLink }).ClickAsync();
        await Page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(email);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(Regex.Escape(PageUrls.ResetPassword), RegexOptions.IgnoreCase));

        var reset = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page, reset.Token!);

        await Page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(FirstPassword);
        await Page.GetByPlaceholder(AppStrings.ConfirmPassword).FillEnsuringStable(FirstPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ResetPasswordButtonText }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.ResetPasswordSuccessTitle)).ToBeVisibleAsync();

        await SubmitCredentials(email, FirstPassword);
        await Expect(Page).Not.ToHaveURLAsync(SignInPageUrl);

        // A password set before the app asked for longer ones still lets her change it: here, one shorter than allowed.
        const string legacyPassword = "123456";
        await SetPasswordHash(server, email, legacyPassword);

        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Password, Exact = true }).ClickAsync();
        await Page.GetByLabel(AppStrings.OldPassword, new() { Exact = true }).FillEnsuringStable(legacyPassword);
        await Page.GetByLabel(AppStrings.NewPassword, new() { Exact = true }).FillEnsuringStable(SecondPassword);
        await Page.GetByLabel(AppStrings.ConfirmNewPassword, new() { Exact = true }).FillEnsuringStable(SecondPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ChangePasswordButtonText }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.PasswordChangedSuccessfullyMessage)).ToBeVisibleAsync();

        // The password she replaced is refused, which a success message can't show, and the new one lets her in.
        await SignOut();
        await SubmitCredentials(email, legacyPassword);
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.InvalidUserCredentials)).ToBeVisibleAsync();

        await SubmitCredentials(email, SecondPassword);
        await Expect(Page).Not.ToHaveURLAsync(SignInPageUrl);
    }

    [TestMethod]
    public async Task ForgotPasswordTakesTheTypedEmail_And_AnExpiredCodeGoesBackToResend()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);
        await SignOut();

        // A wrong password is refused, and the "forgot password" link opens on the email tab with her address in it.
        await SubmitCredentials(email, FirstPassword);
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.InvalidUserCredentials)).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.ForgotPasswordLink }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(Regex.Escape(PageUrls.ForgotPassword), RegexOptions.IgnoreCase));
        await Expect(Page.GetByPlaceholder(AppStrings.EmailPlaceholder)).ToHaveValueAsync(email);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(Regex.Escape(PageUrls.ResetPassword), RegexOptions.IgnoreCase));

        // Her code runs out while she types the new password.
        var expired = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page, expired.Token!);
        await ExpireResetPasswordCode(server, email);

        await Page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(FirstPassword);
        await Page.GetByPlaceholder(AppStrings.ConfirmPassword).FillEnsuringStable(FirstPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ResetPasswordButtonText }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.ExpiredToken)).ToBeVisibleAsync();

        // She is back at the code: Resend mails a new one, and the password she typed is still there.
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Resend }).ClickAsync();
        var fresh = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword && ReferenceEquals(e, expired) is false, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page, fresh.Token!);

        await Expect(Page.GetByPlaceholder(AppStrings.PasswordPlaceholder)).ToHaveValueAsync(FirstPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ResetPasswordButtonText }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.ResetPasswordSuccessTitle)).ToBeVisibleAsync();
    }

    private static async Task ExpireResetPasswordCode(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var lifetime = scope.ServiceProvider.GetRequiredService<IOptions<ServerApiSettings>>().Value.Identity.ResetPasswordTokenLifetime;

        var user = await userManager.FindByEmailAsync(email);
        user!.ResetPasswordTokenRequestedOn -= lifetime + TimeSpan.FromMinutes(1);
        await userManager.UpdateAsync(user);
    }

    private static Regex SignInPageUrl => new(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase);

    private async Task SubmitCredentials(string email, string password)
    {
        await Page.GoToInApp(PageUrls.SignIn);

        // The panel enables this button once it holds the address, so it says the app, not just the page, has it.
        var emailAccepted = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });
        await Page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(email, until: () => emailAccepted.IsEnabledAsync());
        await Page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(password);

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();
    }

    private static async Task SetPasswordHash(AppTestServer server, string email, string password)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = await userManager.FindByEmailAsync(email);
        user!.PasswordHash = userManager.PasswordHasher.HashPassword(user, password);
        await userManager.UpdateAsync(user);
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
