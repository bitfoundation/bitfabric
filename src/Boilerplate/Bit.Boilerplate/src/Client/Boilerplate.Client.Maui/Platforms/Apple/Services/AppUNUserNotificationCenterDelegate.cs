using Foundation;
using UserNotifications;

namespace Boilerplate.Client.Maui.Platforms.Apple.Services;

public partial class AppUNUserNotificationCenterDelegate : UNUserNotificationCenterDelegate
{
    public override async void DidReceiveNotificationResponse(UNUserNotificationCenter center, UNNotificationResponse response, Action completionHandler)
    {
        // Runs when user taps on push notification.
        try
        {
            var pageUrl = response.Notification.Request.Content.UserInfo.ObjectForKey(new NSString("pageUrl")) as NSString;
            if (pageUrl != null)
            {
                await Core.Components.Routes.OpenUniversalLink(pageUrl);
            }
        }
        catch (Exception exp)
        {
            MauiProgram.LogException(exp, "AppUNUserNotificationCenterDelegate.DidReceiveNotificationResponse");
        }
        finally
        {
            completionHandler();
        }
    }

    public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification, Action<UNNotificationPresentationOptions> completionHandler)
    {
        // Displays the notification when the app is in the foreground.
        completionHandler(UNNotificationPresentationOptions.Alert |
            UNNotificationPresentationOptions.Badge |
            UNNotificationPresentationOptions.Sound);
    }
}
