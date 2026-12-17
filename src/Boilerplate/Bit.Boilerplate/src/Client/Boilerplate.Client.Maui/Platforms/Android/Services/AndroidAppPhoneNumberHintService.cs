using Android.App;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common;
using Android.Gms.Common.Apis;
using Android.Gms.Extensions;
using AndroidX.Activity;
using AndroidX.Activity.Result;
using AndroidX.Activity.Result.Contract;

namespace Boilerplate.Client.Maui.Platforms.Android.Services;

// Google Play services' Phone Number Hint: Android's own list of the SIM's numbers, with no permission and no Google account.
public partial class AndroidAppPhoneNumberHintService : IAndroidAppPhoneNumberHintService
{
    public bool IsSupported => GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(Platform.AppContext) is ConnectionResult.Success;

    public async Task<string?> GetPhoneNumber(CancellationToken cancellationToken)
    {
        if (Platform.CurrentActivity is not ComponentActivity activity) return null;

        var client = Identity.GetSignInClient(activity);

        PendingIntent hintIntent;

        try
        {
            hintIntent = await client.GetPhoneNumberHintIntent(GetPhoneNumberHintIntentRequest.InvokeBuilder().Build()).AsAsync<PendingIntent>();
        }
        catch (ApiException)
        {
            // The device has no number to offer.
            return null;
        }

        var result = new TaskCompletionSource<ActivityResult?>(TaskCreationOptions.RunContinuationsAsynchronously);

        // Registered on demand rather than in MainActivity.OnCreate, and dropped once the user answers.
        ActivityResultLauncher? launcher = null;
        launcher = activity.ActivityResultRegistry.Register(nameof(AndroidAppPhoneNumberHintService), new ActivityResultContracts.StartIntentSenderForResult(), new HintResultCallback(activityResult =>
        {
            launcher?.Unregister();
            result.TrySetResult(activityResult);
        }));
        launcher.Launch(new IntentSenderRequest.Builder(hintIntent).Build());

        if (await result.Task.WaitAsync(cancellationToken) is not { ResultCode: (int)Result.Ok } picked) return null;

        try
        {
            return client.GetPhoneNumberFromIntent(picked.Data);
        }
        catch (ApiException)
        {
            return null;
        }
    }

    private sealed class HintResultCallback(Action<ActivityResult?> onResult) : Java.Lang.Object, IActivityResultCallback
    {
        public void OnActivityResult(Java.Lang.Object? result) => onResult(result as ActivityResult);
    }
}
