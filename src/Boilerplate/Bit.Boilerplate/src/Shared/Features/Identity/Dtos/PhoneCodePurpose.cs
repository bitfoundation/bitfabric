namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>The step a texted code belongs to, so a page gets its own code over WhatsApp or Telegram and never another step's.</summary>
public enum PhoneCodePurpose
{
    SignIn,
    TwoFactor,
    ConfirmPhoneNumber,
    ResetPassword,
    ChangePhoneNumber,
    ElevatedAccess
}
