namespace Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

/// <summary>
/// The way the sign-in panel signs in, which its user can switch.
/// </summary>
public enum SignInPanelType
{
    /// <summary>
    /// Shows the email or phone field and the button that sends a magic link and a one-time code,
    /// where the sign-in page and the sign-in dialog start.
    /// </summary>
    Otp,

    /// <summary>
    /// Shows the email or phone field and the password, with Continue.
    /// </summary>
    Password
}
