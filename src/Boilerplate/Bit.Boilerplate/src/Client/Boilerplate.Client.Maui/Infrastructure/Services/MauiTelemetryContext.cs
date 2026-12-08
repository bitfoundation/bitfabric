// [mirror] telemetry context properties - keep in sync with:
// - src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsTelemetryContext.cs

namespace Boilerplate.Client.Maui.Infrastructure.Services;

public class MauiTelemetryContext : AppTelemetryContext
{
    //-:cnd:noEmit
#if Linux
    // Created before the app is built, when Essentials doesn't answer on Linux yet. GTK's DeviceInfo would name
    // neither Linux nor the distribution, while a session's device shows both.
    public override string? Platform { get; set; } = $"Linux {GetDistributionName()}";
#else
    public override string? Platform { get; set; } = $"{DeviceInfo.Current.Manufacturer} {(AppPlatform.IsIosOnMacOS ? DevicePlatform.macOS : DeviceInfo.Current.Platform)} {DeviceInfo.Current.Version}";

    public override string? AppVersion { get; set; } = VersionTracking.CurrentVersion;
#endif

    public override string? WebView { get; set; } =
#if Android
        $"{Android.Webkit.WebView.CurrentWebViewPackage?.PackageName} {Android.Webkit.WebView.CurrentWebViewPackage?.VersionName}";
#elif Windows
        $"EdgeWebView2 {Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString()}";
#elif Linux
        $"WebKitGTK {WebKit.Functions.GetMajorVersion()}.{WebKit.Functions.GetMinorVersion()}.{WebKit.Functions.GetMicroVersion()}";
#else
        null;
#endif
#if Linux

    /// <summary>The distribution and its version, such as Ubuntu 26.04 LTS, from os-release.</summary>
    private static string GetDistributionName()
    {
        try
        {
            return File.ReadLines("/etc/os-release")
                .FirstOrDefault(line => line.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))?
                .Split('=', 2)[1].Trim('"') ?? Environment.OSVersion.Version.ToString();
        }
        catch (IOException)
        {
            return Environment.OSVersion.Version.ToString();
        }
    }
#endif
}
