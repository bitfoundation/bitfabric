namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sign-in page starts, as the sign-in dialog does, with the emailed link and code, so a visitor without a password
/// sees a way in before typing anything; pressed while the field is empty, it asks for the address and puts the cursor in
/// its field, whose description then says it to a screen reader. The password is behind Use Password, a link that keeps the
/// focus. Enter sends the code too.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SignInOffersAWayInWithoutAPasswordTests : AppPageTest
{
    [TestMethod]
    public async Task SignInPage_Should_OfferTheEmailedLinkBeforeAnythingIsTyped()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var emailField = Page.GetByPlaceholder(AppStrings.EmailPlaceholder);
        var sendMagicLink = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(AppStrings.SignInPanelTitle);
        await Expect(emailField).ToBeEmptyAsync();
        await Expect(sendMagicLink).ToBeEnabledAsync();

        await sendMagicLink.ClickAsync();

        await Expect(Page.Locator(".validation-message", new() { HasText = string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.Email) })).ToBeVisibleAsync();
        await Expect(emailField).ToBeFocusedAsync();
        await Expect(emailField).ToHaveAccessibleDescriptionAsync(string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.Email));
        await Expect(Page.Locator(".bit-otp-inp")).ToHaveCountAsync(0);

        // The password is a step away, as in the sign-in dialog.
        var passwordField = Page.GetByPlaceholder(AppStrings.PasswordPlaceholder);
        await Expect(passwordField).ToHaveCountAsync(0);
        await Page.GetByText(AppStrings.SignInByPassword, new() { Exact = true }).ClickAsync();
        await Expect(passwordField).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignInByOtp, Exact = true })).ToBeFocusedAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true })).ToBeVisibleAsync();
        await Page.GetByText(AppStrings.SignInByOtp, new() { Exact = true }).ClickAsync();

        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        await Page.GetByPlaceholder(AppStrings.PhoneNumberPlaceholder).PressAsync("Enter");
        await Expect(Page.Locator(".validation-message", new() { HasText = string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.PhoneNumber) })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Email, Exact = true }).ClickAsync();
        await emailField.PressSequentiallyAsync(MagicLinkSignInUtils.NewTestEmail());
        await emailField.PressAsync("Enter");
        await Expect(Page.Locator(".bit-otp-inp")).ToHaveCountAsync(6);

        // A link leaves the open code box at the first press.
        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, CultureInfoManager.GetCurrentCultureUrl(PageUrls.Home)).ToString());
    }
}
