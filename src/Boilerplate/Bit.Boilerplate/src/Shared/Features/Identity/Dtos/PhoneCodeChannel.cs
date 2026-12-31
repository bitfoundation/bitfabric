namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>Where a code the app texted can go too, when the user asks for it (See <see cref="SendPhoneCodeRequestDto"/>).</summary>
public enum PhoneCodeChannel
{
    WhatsApp = 0,
    Telegram = 1
}
