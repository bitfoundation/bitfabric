using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// Types credentials into the <c>SignInPanel</c> - the sign in page's, or the <c>SignInModal</c>'s - in a way that
/// survives pre-rendering.
/// <para>
/// With pre-rendering on, the panel is on screen well before the app is interactive, and everything in it is markup
/// nobody is listening to: what is typed reaches the model only once the app runs (See typedEarly.ts), and a test that
/// doesn't wait goes on to click a button whose model has received nothing yet. The symptom is never "the fill failed" - it is
/// the Continue click bouncing back to the sign in page with "Either provide username, email or phone number", or the
/// send button asking for the address that was typed.
/// </para>
/// </summary>
public static class SignInPanelUtils
{
    /// <summary>
    /// Switches the panel, which starts with the magic link, to its password with the "Use Password" link. It waits for
    /// the app to attach first: until then the panel is markup nobody is listening to, and on a cold WebAssembly boot
    /// that lasts far longer than any fill loop can sensibly keep retrying for.
    /// </summary>
    public static async Task UsePassword(IPage page)
    {
        await page.WaitForBlazorInteractive();

        var passwordField = page.GetByPlaceholder(AppStrings.PasswordPlaceholder);
        if (await passwordField.IsVisibleAsync())
            return;

        await page.GetByText(AppStrings.SignInByPassword, new() { Exact = true }).ClickAsync();
        await passwordField.WaitForAsync();
    }

    /// <summary>
    /// Switches the panel to its password and fills both fields. The e-mail carries the wait, until the forgot password
    /// link takes the address along, which only the panel's model gives it; the password field has no signal of its own.
    /// </summary>
    public static async Task FillCredentials(IPage page, string email, string password)
    {
        await UsePassword(page);

        var emailAccepted = MagicLinkSignInUtils.AddressAccepted(page, email);
        await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(email, until: () => emailAccepted.IsVisibleAsync());

        await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(password);
    }

    /// <summary><see cref="FillCredentials"/>, then Continue.</summary>
    public static async Task SubmitCredentials(IPage page, string email, string password)
    {
        await FillCredentials(page, email, password);

        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();
    }

    /// <summary>
    /// Signs in the way a user does: opens the sign in page, types the credentials and continues, then waits until the
    /// app's home has taken them on to their projects, with their account in the header.
    /// </summary>
    public static async Task SignIn(IPage page, AppTestServer server, string email, string password, string displayName)
    {
        await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        await SubmitCredentials(page, email, password);

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"^{Regex.Escape(server.WebAppAddress.ToString())}.*{PageUrls.Projects}$"));
        await Assertions.Expect(AppShellPage.AccountMenuButton(page, displayName)).ToBeVisibleAsync();
    }
}
