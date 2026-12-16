using UIKit;
using Foundation;
using AuthenticationServices;

namespace Boilerplate.Client.Maui.Platforms.iOS.Services;

/// <summary>
/// Apple's own sign-in sheet, which signs in with Face ID or Touch ID without leaving the app. Apple hands over the
/// user's name on the first sign-in only. Closing the sheet signs no one in.
/// </summary>
public partial class iOSOneTapSignInService : IOneTapSignInService
{
    public string Provider => "Apple";

    public bool IsSupported => true;

    public async Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken)
    {
        var request = new ASAuthorizationAppleIdProvider().CreateRequest();
        request.RequestedScopes = [ASAuthorizationScope.FullName, ASAuthorizationScope.Email];

        // MAUI's AppleSignInAuthenticator reports closing the sheet as any other error, so the sheet is asked for here.
        var sheet = new Sheet(WindowStateManager.Default.GetCurrentUIWindow() ?? throw new InvalidOperationException("There is no window to show the sheet on."));
        var controller = new ASAuthorizationController([request]) { Delegate = sheet, PresentationContextProvider = sheet };
        controller.PerformRequests();

        var credential = await sheet.Result.Task.WaitAsync(cancellationToken);
        GC.KeepAlive(controller);

        if (credential?.IdentityToken is null) return null;

        var fullName = credential.FullName is null ? null : NSPersonNameComponentsFormatter.GetLocalizedString(credential.FullName, NSPersonNameComponentsFormatterStyle.Default, 0);

        return (new NSString(credential.IdentityToken, NSStringEncoding.UTF8).ToString(), string.IsNullOrWhiteSpace(fullName) ? null : fullName);
    }

    private sealed class Sheet(UIWindow window) : NSObject, IASAuthorizationControllerDelegate, IASAuthorizationControllerPresentationContextProviding
    {
        public TaskCompletionSource<ASAuthorizationAppleIdCredential?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public UIWindow GetPresentationAnchor(ASAuthorizationController controller) => window;

        [Export("authorizationController:didCompleteWithAuthorization:")]
        public void DidComplete(ASAuthorizationController controller, ASAuthorization authorization)
            => Result.TrySetResult(authorization.GetCredential<ASAuthorizationAppleIdCredential>());

        [Export("authorizationController:didCompleteWithError:")]
        public void DidComplete(ASAuthorizationController controller, NSError error)
        {
            if (error.Code == (nint)(long)ASAuthorizationError.Canceled)
            {
                Result.TrySetResult(null);
            }
            else
            {
                Result.TrySetException(new NSErrorException(error));
            }
        }
    }
}
