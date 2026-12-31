namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>The step a texted code belongs to, so a page gets its own code over WhatsApp or Telegram and never another step's.</summary>
public enum PhoneCodePurpose
{
    SignIn = 0,
    TwoFactor = 1,
    ConfirmPhoneNumber = 2,
    ResetPassword = 3,
    ChangePhoneNumber = 4,
    ElevatedAccess = 5
}
