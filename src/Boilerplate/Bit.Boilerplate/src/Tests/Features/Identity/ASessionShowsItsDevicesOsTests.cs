using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sessions list shows each device's OS as a picture, read off the <see cref="UserSessionDto.DeviceInfo"/> the server
/// names it by (See HttpRequestExtensions.GetDeviceInfo): the device an app describes, or a browser's OS.
/// </summary>
[TestClass]
public class ASessionShowsItsDevicesOsTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow("App on Linux Ubuntu 26.04 LTS", "linux.png", DisplayName = "the Linux app")]
    [DataRow("Firefox on Linux", "linux.png", DisplayName = "the web on Linux")]
    [DataRow("App on Google Android 16", "android.png", DisplayName = "the Android app")]
    [DataRow("Android app", "android.png", DisplayName = "an app that didn't describe its device")]
    [DataRow("Chrome on Android", "android.png", DisplayName = "the web on Android")]
    [DataRow("App on Apple iOS 26.1", "apple.png", DisplayName = "the iOS app")]
    [DataRow("App on Apple macOS 26.1", "apple.png", DisplayName = "the macOS app")]
    [DataRow("Safari on iPhone", "apple.png", DisplayName = "the web on an iPhone")]
    [DataRow("Safari on macOS", "apple.png", DisplayName = "the web on a Mac")]
    [DataRow("App on Dell Inc. WinUI 10.0.26100", "windows.png", DisplayName = "the MAUI app on Windows")]
    [DataRow("App on Microsoft Windows 10.0.26100", "windows.png", DisplayName = "the Windows app")]
    [DataRow("Edge on Windows", "windows.png", DisplayName = "the web on Windows")]
    [DataRow("Darwin 25.0", "unknown.png", DisplayName = "win inside a word isn't Windows")]
    [DataRow("Chrome on ChromeOS", "unknown.png", DisplayName = "an OS with no picture")]
    [DataRow("", "unknown.png", DisplayName = "no device info")]
    [DataRow(null, "unknown.png", DisplayName = "no device info at all")]
    public void ASession_Should_ShowItsDevicesOs(string? deviceInfo, string image)
    {
        var session = new UserSessionDto { DeviceInfo = deviceInfo };

        Assert.EndsWith($"/{image}", session.ImageUrl);
    }

    [TestMethod, TestCategory("FastTest")]
    public void AnAuthorizedApplication_Should_ShowItsOwnPicture()
    {
        var session = new UserSessionDto { DeviceInfo = "App on Linux Ubuntu 26.04 LTS", OAuthClientId = "vscode" };

        Assert.EndsWith("/oauth.png", session.ImageUrl);
    }
}
