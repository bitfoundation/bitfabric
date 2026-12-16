namespace Boilerplate.Client.Core.Infrastructure.Services.Contracts;

/// <summary>
/// The device's own sign-in sheet the one-tap button opens in the native apps: Android's Google sheet, and Apple's sheet
/// on an iPhone or iPad. The web app has Google's own button instead (See OneTapSignInButton).
/// </summary>
public interface IOneTapSignInService
{
    /// <summary>Google or Apple, as the server names the provider.</summary>
    string Provider { get; }

    bool IsSupported { get; }

    /// <summary>The ID token, with the name Apple hands over on the first sign-in only, or null when the sheet is closed.</summary>
    Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken);
}
