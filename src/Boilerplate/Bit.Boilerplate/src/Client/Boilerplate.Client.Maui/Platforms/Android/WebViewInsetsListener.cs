using AndroidX.Core.View;
using AView = Android.Views.View;

namespace Boilerplate.Client.Maui.Platforms.Android;

/// <summary>
/// Gives the WebView no window insets, so the page's <c>env(safe-area-inset-*)</c> stays 0: the page's
/// <c>SafeAreaEdges</c> pads it natively for the system bars and the keyboard, and while the keyboard animates
/// MAUI hands the page's children the system bars' insets, which moved the whole page until the animation ended.
/// </summary>
public partial class WebViewInsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
{
    public WindowInsetsCompat? OnApplyWindowInsets(AView? v, WindowInsetsCompat? insets)
    {
        return v is null ? WindowInsetsCompat.Consumed : ViewCompat.OnApplyWindowInsets(v, WindowInsetsCompat.Consumed);
    }
}
