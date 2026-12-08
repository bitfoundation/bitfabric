namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user moves her account onto a phone number, then onto another e-mail address, from the account section, and signs in
/// through each. Each move takes two proofs: a step-up code sent to what she already holds, and a code sent to what she
/// claims. A wrong code counts against her like a wrong password, another account's address is refused, and the move
/// signs her out of every device. Each sign-in after a move is on another device, as the app signs the one that made it
/// out at a moment of its own choosing.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ChangeEmailOrPhoneTests : AppPageTest
{
    [TestMethod]
    public async Task ChangeEmailOrPhone()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var user = await TestUser.CreateAndSignIn(Page, server, cancellationToken);
        var someoneElse = await TestUser.Create(server, cancellationToken);
        var phoneNumber = NewPhoneNumber();
        var newEmail = MagicLinkSignInUtils.NewTestEmail();

        // The phone number: the step-up code is mailed to her address, the only identifier she has...
        await Page.GoToInApp(AccountSectionUrl);
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        await FillPhoneNumber(Page.GetByPlaceholder(AppStrings.NewPhoneNumberPlaceholder), phoneNumber);

        var textedBefore = TextedCount(server);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();

        var stepUpByEmail = await server.WaitForCapturedEmail(user.Email, e => e.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(StepUpPrompt(Page), stepUpByEmail.Token!);

        // ...and the code texted to the number goes in the Phone tab's own form.
        var changePhoneCode = await NextTextedCode(server, phoneNumber, textedBefore);
        await BitOtpInputUtils.FillOtpInputs(FormOf(Page, AppStrings.PhoneTokenConfirmButtonText), changePhoneCode);
        await Eventually(async () => (await ReadUser(server, user.Id)).PhoneNumberConfirmed, "The number never became the account's.");

        // The number signs her in now, with the code texted to it.
        await using var phoneDevice = await NewBrowserContext(server);
        var phonePage = await OpenSignInPage(phoneDevice, server);
        await phonePage.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        await FillPhoneNumber(phonePage.GetByPlaceholder(AppStrings.PhoneNumberPlaceholder), phoneNumber);

        textedBefore = TextedCount(server);
        await phonePage.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendOtpButtonText }).ClickAsync();
        await BitOtpInputUtils.FillOtpInputs(phonePage, await NextTextedCode(server, phoneNumber, textedBefore));
        await Expect(phonePage).Not.ToHaveURLAsync(SignInPageUrl);

        // That sign-in proved the number, so it starts with the step-up; her password doesn't, and the change below asks again.
        await using var passwordDevice = await NewBrowserContext(server);
        var passwordPage = await passwordDevice.NewPageAsync();
        await user.SignIn(passwordPage, server);

        // The e-mail address. Another account's address is refused, and she is told so. The step-up code it asks for first
        // is read from the text message, which only reaches her because the number became one of her identifiers.
        await passwordPage.GoToInApp(AccountSectionUrl);
        await passwordPage.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Email, Exact = true }).ClickAsync();
        await passwordPage.GetByPlaceholder(AppStrings.NewEmailPlaceholder).FillEnsuringStable(someoneElse.Email);

        textedBefore = TextedCount(server);
        await passwordPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();
        await BitOtpInputUtils.FillOtpInputs(StepUpPrompt(passwordPage), await NextTextedCode(server, phoneNumber, textedBefore));
        await Expect(BitSnackBarUtils.GetSnackBar(passwordPage, AppStrings.DuplicateEmailOrPhoneNumber)).ToBeVisibleAsync();

        // Her own new address gets a code; a wrong one counts against her like a wrong password, so it can't be guessed.
        await passwordPage.GetByPlaceholder(AppStrings.NewEmailPlaceholder).FillEnsuringStable(newEmail);
        await passwordPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.Submit }).ClickAsync();
        var changeEmailCode = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        var before = await ReadUser(server, user.Id);
        await BitOtpInputUtils.FillOtpInputs(FormOf(passwordPage, AppStrings.EmailTokenConfirmButtonText), changeEmailCode.Token == "000000" ? "111111" : "000000");
        await Eventually(async () => (await ReadUser(server, user.Id)).AccessFailedCount == before.AccessFailedCount + 1, "A wrong code wasn't counted.");

        // The right code moves the account onto the new address and signs her devices out at their next refresh. It's pasted,
        // as from the e-mail: written over the rejected code, BitOtpInput drops a character of a code that starts or ends with
        // the one its box held (https://github.com/bitfoundation/bitplatform/issues/15691).
        await PasteCode(FormOf(passwordPage, AppStrings.EmailTokenConfirmButtonText), changeEmailCode.Token!);
        await Eventually(async () => (await ReadUser(server, user.Id)) is { EmailConfirmed: true } after
            && string.Equals(after.Email, newEmail, StringComparison.OrdinalIgnoreCase)
            && after.SecurityStamp != before.SecurityStamp, "The account didn't move onto the new address, or her devices stay signed in.");

        // The magic link mailed to the new address signs her in.
        await using var magicLinkDevice = await NewBrowserContext(server);
        var magicLinkPage = await OpenSignInPage(magicLinkDevice, server);

        var emailAccepted = magicLinkPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });
        await magicLinkPage.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(newEmail, until: () => emailAccepted.IsEnabledAsync());
        await emailAccepted.ClickAsync();

        var magicLink = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        await magicLinkPage.GotoAsync(new Uri(server.WebAppAddress, magicLink.Link!.PathAndQuery).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(magicLinkPage).Not.ToHaveURLAsync(SignInPageUrl);
    }

    private static string AccountSectionUrl => $"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}";

    private static Regex SignInPageUrl => new(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase);

    private static async Task<IPage> OpenSignInPage(IBrowserContext device, AppTestServer server)
    {
        var page = await device.NewPageAsync();
        await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        // Pre-rendered, the form is on screen before the app listens to it.
        await page.WaitForBlazorInteractive();

        return page;
    }

    /// <summary>The dialog that asks for the step-up code.</summary>
    private static ILocator StepUpPrompt(IPage page) => page.Locator(".bit-mdl", new() { Has = page.Locator(".bit-otp-inp") });

    /// <summary>The form whose button reads <paramref name="submitButtonText"/>: every code box on the page looks alike.</summary>
    private static ILocator FormOf(IPage page, string submitButtonText) => page.Locator("form", new() { Has = page.GetByRole(AriaRole.Button, new() { Name = submitButtonText }) });

    /// <summary>Pastes <paramref name="code"/> into the first code box in <paramref name="scope"/>.</summary>
    private async Task PasteCode(ILocator scope, string code)
    {
        var firstInput = scope.Locator(".bit-otp-inp").First;

        // While the code before it is checked, the boxes are read-only and drop a paste.
        await Expect(firstInput).ToBeEditableAsync();

        await firstInput.EvaluateAsync("""
            (input, code) => {
                const data = new DataTransfer();
                data.setData('text/plain', code);
                const paste = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
                // Firefox gives an event constructed with clipboardData an empty one of its own.
                Object.defineProperty(paste, 'clipboardData', { value: data });
                input.dispatchEvent(paste);
            }
            """, code);
    }

    private static async Task FillPhoneNumber(ILocator phoneInput, string phoneNumber)
    {
        await phoneInput.FillAsync(phoneNumber);
        await phoneInput.BlurAsync();

        // The field keeps the number without its country code once it has taken it.
        await Assertions.Expect(phoneInput).ToHaveValueAsync(phoneNumber["+1".Length..]);
    }

    private static readonly int[] usAreaCodes = [201, 202, 212, 213, 305, 312, 404, 415, 512, 617, 702, 713];

    /// <summary>
    /// A new US number per run: the database outlives a run, and a number another account holds can't be taken. Nothing is
    /// texted for real, as the test server captures every text message.
    /// </summary>
    private static string NewPhoneNumber()
    {
        var exchange = Random.Shared.Next(200, 1000);

        // N11 codes (411, 911, ...) are no exchange.
        if (exchange % 100 is 11)
        {
            exchange++;
        }

        return FormattableString.Invariant($"+1{usAreaCodes[Random.Shared.Next(usAreaCodes.Length)]}{exchange}{Random.Shared.Next(0, 10_000):D4}");
    }

    private static int TextedCount(AppTestServer server) => server.ApiApp.Services.GetRequiredService<SmsCaptureStore>().Captured.Count;

    /// <summary>The six-digit code in the first text message to <paramref name="phoneNumber"/> after the first <paramref name="textedBefore"/>.</summary>
    private static async Task<string> NextTextedCode(AppTestServer server, string phoneNumber, int textedBefore)
    {
        var store = server.ApiApp.Services.GetRequiredService<SmsCaptureStore>();
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            if (store.Captured.Skip(textedBefore).FirstOrDefault(sms => sms.PhoneNumber == phoneNumber) is { } sms)
                return Regex.Match(sms.MessageText, @"\d{6}").Value;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"Nothing new was texted to {phoneNumber}.");

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }

    private static async Task<User> ReadUser(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.Id == userId);
    }

    private static async Task Eventually(Func<Task<bool>> condition, string because)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (await condition() is false)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail(because);

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }
}
