//+:cnd:noEmit
using UIKit;
using Foundation;
//#if (notification == true)
using Boilerplate.Client.Maui.Platforms.Apple.Services;
//#endif

namespace Boilerplate.Client.Maui.Platforms.Apple;

[Register(nameof(AppDelegate))]
public partial class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    //#if (notification == true)
    private IPushNotificationService NotificationService => IPlatformApplication.Current!.Services.GetRequiredService<IPushNotificationService>();

    [Export("application:didFinishLaunchingWithOptions:")]
    //#endif
    public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
    {
        //#if (notification == true)
        NotificationService.IsAvailable(default).ContinueWith(task =>
        {
            if (task.IsFaulted)
            {
                MauiProgram.LogException(task.Exception, reportedBy: nameof(NotificationService.IsAvailable));
                return;
            }

            if (task.Result is false)
                return;

            _ = ApplePushNotificationService.Configure().ContinueWith(configure =>
            {
                if (configure.IsFaulted)
                {
                    MauiProgram.LogException(configure.Exception, reportedBy: nameof(ApplePushNotificationService.Configure));
                }
            }, TaskScheduler.Default);
        }, TaskScheduler.Default);

        // The push notification whose tap launched the app.
        using var userInfo = launchOptions?.ObjectForKey(UIApplication.LaunchOptionsRemoteNotificationKey) as NSDictionary;
        var pageUrl = userInfo?.ObjectForKey(new NSString("pageUrl")) as NSString;
        if (pageUrl != null)
        {
            _ = Core.Components.Routes.OpenUniversalLink(pageUrl);
        }
        //#endif

        return base.FinishedLaunching(application, launchOptions!);
    }

    //#if (notification == true)
    [Export("application:didRegisterForRemoteNotificationsWithDeviceToken:")]
    public async void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken)
    {
        try
        {
            NotificationService.Token = Convert.ToHexString(deviceToken.ToArray());
            await NotificationService.Subscribe(default);
        }
        catch (Exception exp)
        {
            IPlatformApplication.Current!.Services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp);
        }
    }

    [Export("application:didFailToRegisterForRemoteNotificationsWithError:")]
    public void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error)
    {
        IPlatformApplication.Current!.Services.GetRequiredService<ClientExceptionHandlerBase>().Handle(new InvalidOperationException(error.Description.ToString()));
    }
    //#endif
}
