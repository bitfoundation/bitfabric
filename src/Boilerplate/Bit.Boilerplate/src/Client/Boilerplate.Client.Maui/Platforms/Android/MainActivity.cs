//+:cnd:noEmit
using Java.Net;
using Android.OS;
using Android.App;
using Android.Content;
using Android.Content.PM;
//#if (notification == true)
using Android.Gms.Tasks;
using Plugin.LocalNotification.Core.Models;
//#endif
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Client.Maui.Platforms.Android;

[IntentFilter([Intent.ActionView],
                        DataSchemes = ["https", "http"],
                        DataHosts = ["use-your-web-app-url-here.com"],
                        // the following app links will be opened in app instead of browser if the app is installed on Android device.
                        DataPaths = [PageUrls.Home],
                        DataPathPrefixes = [
                            "/en-US", "/en-GB", "/nl-NL", "/fa-IR", "/sv-SE", "/hi-IN", "/zh-CN", "/es-ES", "/fr-FR", "/ar-SA", "/de-DE", "/da-DK",
                            "/en-us", "/en-gb", "/nl-nl", "/fa-ir", "/sv-se", "/hi-in", "/zh-cn", "/es-es", "/fr-fr", "/ar-sa", "/de-de", "/da-dk",
                            PageUrls.Confirm, PageUrls.ForgotPassword, PageUrls.Settings, PageUrls.ResetPassword, PageUrls.SignIn,
                            PageUrls.SignUp, PageUrls.NotAuthorized, PageUrls.NotFound, PageUrls.Terms, PageUrls.PrivacyPolicy, PageUrls.About,
                            PageUrls.Roles, PageUrls.Users, PageUrls.OAuthClients, PageUrls.OAuthConsent, PageUrls.BackgroundJobs,
                            PageUrls.AppSettings, PageUrls.ActivityLog, PageUrls.Diagnostic,
                            //#if (multitenant == true)
                            PageUrls.ManageMyTenants, PageUrls.ManageAllTenants,
                            //#endif
                            //#if (module == "Admin")
                            PageUrls.AddOrEditProduct, PageUrls.Categories, PageUrls.Dashboard, PageUrls.Products,
                            //#endif
                            //#if (module == "Sales")
                            PageUrls.Product, PageUrls.Orders, PageUrls.Customers, PageUrls.Payments, PageUrls.Discounts, PageUrls.Reports,
                            //#endif
                            //#if (offlineDb == true)
                            PageUrls.OfflineTodo,
                            //#elseif (sample == true)
                            PageUrls.Todo,
                            //#endif
                            //#if (signalR == true)
                            PageUrls.SystemPrompts,
                            PageUrls.SupportRequests,
                            //#endif
                            ],
                        AutoVerify = true,
                        Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable])]

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public partial class MainActivity : MauiAppCompatActivity
    //#if (notification == true)
    , IOnSuccessListener
//#endif
{
    //#if (notification == true)
    private IPushNotificationService PushNotificationService => IPlatformApplication.Current!.Services.GetRequiredService<IPushNotificationService>();
    //#endif

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        Routes.WaitForNewWindow();

        // https://github.com/dotnet/maui/issues/24742
        Theme?.ApplyStyle(Resource.Style.OptOutEdgeToEdgeEnforcement, force: false);

        base.OnCreate(savedInstanceState);

        // What started the closed app. Android hands over the same intent again when it recreates the activity and when
        // the app is reopened from Recents, where following it once more would leave the page the user was on.
        if (savedInstanceState is null && Intent?.Flags.HasFlag(ActivityFlags.LaunchedFromHistory) is false)
        {
            OpenDeepLink(Intent);
            //#if (notification == true)
            HandlePushNotificationTap(Intent);
            //#endif
        }

        //#if (notification == true)
        PushNotificationService.IsAvailable(default).ContinueWith(task =>
        {
            if (task.IsFaulted)
            {
                MauiProgram.LogException(task.Exception, reportedBy: nameof(IPushNotificationService.IsAvailable));
                return;
            }

            if (task.Result)
            {
                Services.AndroidPushNotificationService.Configure();
            }
        }, TaskScheduler.Default);
        //#endif
    }

    /// <summary>
    /// The activity is exported (it is the launcher activity), so any app on the device can send it an explicit
    /// intent whose data is not an http(s) url at all. <c>new URL("myscheme://x")</c> throws MalformedURLException,
    /// and an unhandled throw inside <c>OnCreate</c> kills the process on launch, so the parse is guarded here.
    /// <c>Routes.OpenUniversalLink</c> validates the resulting path before navigating to it.
    /// </summary>
    private static void OpenDeepLink(Intent? intent)
    {
        var url = intent?.DataString;
        if (string.IsNullOrWhiteSpace(url))
            return;

        string? path;
        try
        {
            var parsedUrl = new URL(url);
            path = parsedUrl.Ref is { } fragment ? $"{parsedUrl.File}#{fragment}" : parsedUrl.File;
        }
        catch (Exception exp)
        {
            MauiProgram.LogException(exp, reportedBy: nameof(OpenDeepLink));
            return;
        }

        _ = Routes.OpenUniversalLink(string.IsNullOrWhiteSpace(path) ? PageUrls.Home : path);
    }

    //#if (notification == true)
    private static void HandlePushNotificationTap(Intent? intent)
    {
        if (intent is null)
            return;

        // The app was open as the notification arrived (See PushNotificationFirebaseMessagingService's OnMessageReceived).
        var dataString = intent.GetStringExtra(RequestConstants.ReturnRequest);
        string? pageUrl = null;
        if (string.IsNullOrWhiteSpace(dataString) is false)
        {
            try
            {
                var request = JsonSerializer.Deserialize<NotificationRequest>(dataString, options: new()
                {
                    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
                });
                if (request?.ReturningData is not null)
                {
                    var returningData = JsonSerializer.Deserialize<Dictionary<string, object>>(request.ReturningData);
                    if (returningData?.ContainsKey("pageUrl") is true)
                    {
                        pageUrl = returningData["pageUrl"]?.ToString();
                    }
                }
            }
            catch (JsonException exp)
            {
                MauiProgram.LogException(exp, reportedBy: nameof(HandlePushNotificationTap));
            }
        }

        // The app was closed as the notification arrived, so Android itself showed it.
        pageUrl ??= intent.Extras?.Get("pageUrl")?.ToString();
        if (string.IsNullOrWhiteSpace(pageUrl) is false)
        {
            _ = Routes.OpenUniversalLink(pageUrl);
        }
    }
    //#endif

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);

        if (intent!.Action is Intent.ActionView) // Handles universal deep links while the app is running.
        {
            OpenDeepLink(intent);
        }

        //#if (notification == true)
        HandlePushNotificationTap(intent); // Handling push notification taps when the app is running.
        //#endif
    }

    //#if (notification == true)
    public void OnSuccess(Java.Lang.Object? result)
    {
        PushNotificationService.Token = result!.ToString();
    }
    //#endif
}
