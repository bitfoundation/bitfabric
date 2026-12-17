using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Identity;

/// <summary>
/// Needs an emulator image with Google Play services, whose SIM has a number. Not parallelized: both apps run on the
/// single connected device/emulator (See AndroidSmokeTests).
/// </summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidAppPhoneNumberHintTests : AppTestBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();

    [TestMethod]
    public async Task FirstTapIntoThePhoneField_Should_FillTheNumberPickedFromTheSimsList()
    {
        var page = await OpenApp(App.AdminPanel);
        await WaitUntilInteractive(page);
        await GoToWhenInteractive(page, PageUrls.SignIn);

        await page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        var phoneInput = page.GetByPlaceholder(AppStrings.PhoneNumberPlaceholder);
        await phoneInput.ClickAsync();

        var picked = new string([.. (await Playwright.TapAndroidPhoneNumber()).Where(char.IsAsciiDigit)]);

        await Expect(phoneInput).Not.ToHaveValueAsync(string.Empty);
        var filled = await phoneInput.InputValueAsync();
        Assert.IsTrue(picked.EndsWith(filled, StringComparison.Ordinal), $"The field holds '{filled}' after '{picked}' was picked.");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendOtpButtonText })).ToBeEnabledAsync();
    }
}
