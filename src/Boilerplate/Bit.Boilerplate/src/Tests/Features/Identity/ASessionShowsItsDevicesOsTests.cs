using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sessions list shows each device's OS as a picture, read off the <see cref="UserSessionDto.DeviceInfo"/> its app
/// reports: the hybrid apps' platform, or the OS Butil reads off a browser's user agent.
/// </summary>
[TestClass]
public class ASessionShowsItsDevicesOsTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow("Linux Ubuntu 26.04 LTS", "linux.png", DisplayName = "the Linux app")]
    [DataRow("Ubuntu Firefox browser", "linux.png", DisplayName = "the web on a distribution Butil names")]
    [DataRow(" Fedora Chrome browser", "linux.png", DisplayName = "the web with no manufacturer")]
    [DataRow(" Linux Chrome browser", "linux.png", DisplayName = "the web on a Linux Butil doesn't name")]
    [DataRow("Google Android 16", "android.png", DisplayName = "the Android app")]
    [DataRow("Samsung Android Chrome browser", "android.png", DisplayName = "the web on Android")]
    [DataRow("Apple iOS 26.1", "apple.png", DisplayName = "the iOS app")]
    [DataRow("Apple macOS 26.1", "apple.png", DisplayName = "the macOS app")]
    [DataRow("Apple macOS Safari browser", "apple.png", DisplayName = "the web on a Mac")]
    [DataRow("Dell Inc. WinUI 10.0.26100", "windows.png", DisplayName = "the MAUI app on Windows")]
    [DataRow("Microsoft Windows 10.0.26100", "windows.png", DisplayName = "the Windows app")]
    [DataRow(" Windows Edge browser", "windows.png", DisplayName = "the web on Windows")]
    [DataRow("Darwin 25.0", "unknown.png", DisplayName = "win inside a word isn't Windows")]
    [DataRow(" Chrome OS Chrome browser", "unknown.png", DisplayName = "an OS with no picture")]
    [DataRow("", "unknown.png", DisplayName = "no device info")]
    [DataRow(null, "unknown.png", DisplayName = "no device info at all")]
    public void ASession_Should_ShowItsDevicesOs(string? deviceInfo, string image)
    {
        var session = new UserSessionDto { DeviceInfo = deviceInfo };

        Assert.AreEqual($"/_content/Boilerplate.Client.Core/images/os/{image}", session.ImageUrl);
    }

    [TestMethod, TestCategory("FastTest")]
    public void AnAuthorizedApplication_Should_ShowItsOwnPicture()
    {
        var session = new UserSessionDto { DeviceInfo = "Linux Ubuntu 26.04 LTS", OAuthClientId = "vscode" };

        Assert.AreEqual("/_content/Boilerplate.Client.Core/images/os/oauth.png", session.ImageUrl);
    }
}
