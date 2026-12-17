namespace Boilerplate.Client.Core.Infrastructure.Services.Contracts;

/// <summary>
/// Offers the SIM's numbers to a phone field in the Android app only. Browsers offer the number they keep to a field that
/// asks for the user's own one (autocomplete="tel", as BitPhoneInput's does); Android's WebView has none to offer, so
/// Scripts/AndroidAppPhoneNumberHint.ts asks this instead.
/// </summary>
public interface IAndroidAppPhoneNumberHintService
{
    bool IsSupported { get; }

    /// <summary>The number picked from Android's list, or null when the list is closed or the device has no number.</summary>
    Task<string?> GetPhoneNumber(CancellationToken cancellationToken);
}
