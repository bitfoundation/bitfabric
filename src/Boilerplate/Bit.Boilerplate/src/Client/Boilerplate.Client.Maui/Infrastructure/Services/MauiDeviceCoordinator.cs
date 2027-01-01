//-:cnd:noEmit
// [mirror] IBitDeviceCoordinator - applying the theme to native chrome - keep in sync with:
// - src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsDeviceCoordinator.cs

using Bit.BlazorUI;

namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// More info at <see cref="IBitDeviceCoordinator"/>
/// </summary>
public partial class MauiDeviceCoordinator : IBitDeviceCoordinator
{
    public async Task ApplyTheme(bool isDark)
    {
        // Only the user's pick is fixed: a theme set here for the device's own would keep the page from following the device.
        Application.Current!.UserAppTheme = MauiProgram.GetPickedTheme();
#if Android
        var window = Platform.CurrentActivity?.Window;
        window!.DecorView!.SystemUiFlags = Android.Views.SystemUiFlags.LightStatusBar;
        if (isDark)
        {
            window!.DecorView!.SystemUiFlags &= ~Android.Views.SystemUiFlags.LightStatusBar;
        }

        // The theme's own page background, so the status bar and the WebView below it meet without a seam. From Android 15
        // on the status bar has no color of its own and shows MainPage's background.
        window.SetStatusBarColor(Android.Graphics.Color.ParseColor(AppThemePresets.Background(isDark)));
#elif iOS
        var statusBarStyle = isDark ? UIKit.UIStatusBarStyle.LightContent : UIKit.UIStatusBarStyle.DarkContent;
        await Device.InvokeOnMainThreadAsync(() =>
        {
            // Works only with Info.plist's UIViewControllerBasedStatusBarAppearance turned off.
            UIKit.UIApplication.SharedApplication.SetStatusBarStyle(statusBarStyle, false);
        });
#elif Mac
        var window = UIKit.UIApplication.SharedApplication.Windows[0].WindowScene;
        window?.Titlebar?.TitleVisibility = UIKit.UITitlebarTitleVisibility.Hidden;
#endif
    }
}
