//+:cnd:noEmit
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Client.Maui;

public partial class MainPage
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(HeadOutlet))]
    public MainPage()
    {
        InitializeComponent();

        // What shows before the WebView has painted anything, and on iOS through it, so it is the theme's background.
        var light = Color.FromArgb(AppThemePresets.LightBackground);
        var dark = Color.FromArgb(AppThemePresets.DarkBackground);
        this.SetAppThemeColor(BackgroundColorProperty, light, dark);
        AppWebView.SetAppThemeColor(BackgroundColorProperty, light, dark);
        //-:cnd:noEmit
#if iOS || Mac

        // The page's maximum scale only stops WebKit from zooming in on a focused field, as in Safari. People still zoom with two fingers.
        AppWebView.BlazorWebViewInitializing += static (_, args) => args.Configuration.IgnoresViewportScaleLimits = true;
#endif
        //+:cnd:noEmit
    }
}
