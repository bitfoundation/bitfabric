namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sign-in page offers the emailed link and code before anything is typed, so a visitor without a password sees a
/// way in; pressed while the field is empty, it asks for the address and puts the cursor in its field.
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

        await Expect(BitSnackBarUtils.GetSnackBar(Page, string.Format(AppStrings.RequiredAttribute_ValidationError, AppStrings.Email))).ToBeVisibleAsync();
        await Expect(emailField).ToBeFocusedAsync();
        await Expect(Page.Locator(".bit-otp-inp")).ToHaveCountAsync(0);
    }
}
