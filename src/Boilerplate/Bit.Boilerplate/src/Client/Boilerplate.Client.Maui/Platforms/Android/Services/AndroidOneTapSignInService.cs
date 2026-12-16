using Android.OS;
using Android.Runtime;
using Boilerplate.Client.Core;
using Android.Gms.Common;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Google.Android.Libraries.Identity.GoogleId;

namespace Boilerplate.Client.Maui.Platforms.Android.Services;

/// <summary>
/// Android's own Google sign-in sheet, through Credential Manager. With one Google account that signed in to the app
/// before, the tap signs in at once; otherwise the sheet lists the device's Google accounts.
/// </summary>
public partial class AndroidOneTapSignInService : IOneTapSignInService
{
    [AutoInject] private ClientCoreSettings settings = default!;

    public string Provider => "Google";

    public bool IsSupported => string.IsNullOrWhiteSpace(settings.GoogleClientId) is false
        && GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(Platform.AppContext) is ConnectionResult.Success;

    public async Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken)
    {
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("There is no activity to show the sheet on.");

        GetCredentialResponse response;

        try
        {
            try
            {
                response = await GetCredential(activity, new GetGoogleIdOption.Builder()
                    .SetFilterByAuthorizedAccounts(true)
                    .SetServerClientId(settings.GoogleClientId!)
                    .SetAutoSelectEnabled(true)
                    .Build(), cancellationToken);
            }
            catch (NoCredentialException)
            {
                // No account has signed in to the app on this device yet.
                response = await GetCredential(activity, new GetSignInWithGoogleOption.Builder(settings.GoogleClientId!).Build(), cancellationToken);
            }
        }
        catch (GetCredentialCancellationException)
        {
            return null;
        }

        if (response.Credential is not CustomCredential { Type: GoogleIdTokenCredential.TypeGoogleIdTokenCredential } credential)
            throw new InvalidOperationException($"Credential Manager answered with a {response.Credential.Type} credential.");

        var googleCredential = GoogleIdTokenCredential.CreateFrom(credential.Data);

        return (googleCredential.IdToken, googleCredential.DisplayName);
    }

    private static async Task<GetCredentialResponse> GetCredential(global::Android.App.Activity activity, CredentialOption option, CancellationToken cancellationToken)
    {
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        var result = new TaskCompletionSource<GetCredentialResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationSignal = new CancellationSignal();
        using var registration = cancellationToken.Register(cancellationSignal.Cancel);

        ICredentialManager.Create(activity).GetCredentialAsync(activity, request, cancellationSignal, ContextCompat.GetMainExecutor(activity), new Callback(result));

        return await result.Task.WaitAsync(cancellationToken);
    }

    private sealed class Callback(TaskCompletionSource<GetCredentialResponse> result) : Java.Lang.Object, ICredentialManagerCallback
    {
        public void OnResult(Java.Lang.Object? response) => result.TrySetResult((GetCredentialResponse)response!);

        // As its own exception type, such as NoCredentialException, for the catch blocks above.
        public void OnError(Java.Lang.Object error) => result.TrySetException(Java.Lang.Object.GetObject<Java.Lang.Throwable>(error.Handle, JniHandleOwnership.DoNotTransfer)!);
    }
}
