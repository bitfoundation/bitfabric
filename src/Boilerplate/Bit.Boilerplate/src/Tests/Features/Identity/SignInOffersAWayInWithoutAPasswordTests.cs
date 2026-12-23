namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sign-in page starts, as the sign-in dialog does, with the emailed link and code, so a visitor without a password
/// sees a way in before typing anything; pressed while the field is empty, it asks for the address and puts the cursor in
/// its field. The password is behind Use Password.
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

        await Expect(emailField).ToBeEmptyAsync();
        await Expect(sendMagicLink).ToBeEnabledAsync();

        await sendMagicLink.ClickAsync();

        await Expect(Page.Locator(".validation-message", new() { HasText = string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.Email) })).ToBeVisibleAsync();
        await Expect(emailField).ToBeFocusedAsync();
        await Expect(Page.Locator(".bit-otp-inp")).ToHaveCountAsync(0);

        // The password is a step away, as in the sign-in dialog.
        var passwordField = Page.GetByPlaceholder(AppStrings.PasswordPlaceholder);
        await Expect(passwordField).ToHaveCountAsync(0);
        await Page.GetByText(AppStrings.SignInByPassword, new() { Exact = true }).ClickAsync();
        await Expect(passwordField).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true })).ToBeVisibleAsync();
    }
}
