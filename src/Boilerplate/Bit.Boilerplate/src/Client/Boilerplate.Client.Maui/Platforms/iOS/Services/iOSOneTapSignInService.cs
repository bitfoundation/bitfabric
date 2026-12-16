namespace Boilerplate.Client.Maui.Platforms.iOS.Services;

/// <summary>
/// Apple's own sign-in sheet, which signs in with Face ID or Touch ID without leaving the app. Apple hands over the
/// user's name on the first sign-in only.
/// </summary>
public partial class iOSOneTapSignInService : IOneTapSignInService
{
    public string Provider => "Apple";

    public bool IsSupported => true;

    public async Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken)
    {
        try
        {
            var result = await AppleSignInAuthenticator.AuthenticateAsync(new() { IncludeEmailScope = true, IncludeFullNameScope = true });

            return (result.IdToken, result.Properties.TryGetValue("name", out var name) ? name : null);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}
