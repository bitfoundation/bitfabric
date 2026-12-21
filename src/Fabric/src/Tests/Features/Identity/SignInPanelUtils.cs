using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// Types credentials into the <c>SignInPanel</c> - the sign in page's, or the <c>SignInModal</c>'s - in a way that
/// survives pre-rendering.
/// <para>
/// With pre-rendering on, the panel is on screen well before the app is interactive, and everything in it is markup
/// nobody is listening to: a value typed into it is discarded the moment hydration swaps that subtree out, and the
/// test goes on to click a button whose model never received anything. The symptom is never "the fill failed" - it is
/// the Continue click bouncing back to the sign in page with "Either provide username, email or phone number", or the
/// send button asking for the address that was typed.
/// </para>
/// </summary>
public static class SignInPanelUtils
{
    /// <summary>
    /// Fills the e-mail field and does not return until the panel's model has the address. Only for the sign in panel:
    /// other forms share nothing with it but the placeholder, and there the signal below never resolves.
    /// </summary>
    public static async Task FillEmail(IPage page, string email)
    {
        // Wait for the app to attach before touching anything: until then the panel is markup nobody is listening to,
        // and on a cold WebAssembly boot that lasts far longer than any fill loop can sensibly keep retrying for.
        await page.WaitForBlazorInteractive();

        var emailAccepted = MagicLinkSignInUtils.AddressAccepted(page, email);

        await page.GetByPlaceholder(AppStrings.EmailPlaceholder)
                  .FillEnsuringStable(email, until: () => emailAccepted.IsVisibleAsync());
    }

    /// <summary>
    /// Fills both credential fields. The e-mail goes first and carries the wait, so by the time the password is typed
    /// the panel is known to be interactive - the password field has no signal of its own, since nothing on the panel
    /// is gated on it.
    /// </summary>
    public static async Task FillCredentials(IPage page, string email, string password)
    {
        await FillEmail(page, email);

        await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(password);
    }

    /// <summary>
    /// Signs in the way a user does: opens the sign in page, types the credentials and continues, then waits until the
    /// app's home has taken them on to their projects, with their account in the header.
    /// </summary>
    public static async Task SignIn(IPage page, AppTestServer server, string email, string password, string displayName)
    {
        await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        await FillCredentials(page, email, password);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"^{Regex.Escape(server.WebAppAddress.ToString())}.*{PageUrls.Projects}$"));
        await Assertions.Expect(AppShellPage.AccountMenuButton(page, displayName)).ToBeVisibleAsync();
    }
}
