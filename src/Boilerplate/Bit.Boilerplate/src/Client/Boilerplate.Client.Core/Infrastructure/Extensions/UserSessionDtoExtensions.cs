//+:cnd:noEmit
using System.Text.RegularExpressions;
using Boilerplate.Shared.Features.Identity.OAuth;

namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>
/// Session presentation, shared by <c>SessionsSection</c> (the user's own list) and <c>UsersPage</c> (the admin's).
/// </summary>
public static partial class UserSessionDtoExtensions
{
    private const string OsImagesUrl = "/_content/Boilerplate.Client.Core/images/os";

    extension(UserSessionDto session)
    {
        /// <summary>An authorized application is not a device, so it never reaches the OS guess below.</summary>
        public string ImageUrl => string.IsNullOrEmpty(session.OAuthClientId)
                                    ? $"{OsImagesUrl}/{GetOsImage(session.DeviceInfo)}"
                                    : $"{OsImagesUrl}/oauth.png";

        public bool IsAuthorizedApplication => string.IsNullOrEmpty(session.OAuthClientId) is false;

        public string? ApplicationName => session.OAuthClientName ?? session.OAuthClientId;

        /// <summary>Where the session comes from, falling back to its IP when no address was resolved for it.</summary>
        public string? DisplayAddress => string.IsNullOrEmpty(session.Address) ? session.IP : session.Address;

        /// <summary>The IP as a detail under <c>DisplayAddress</c>, so it is never shown twice.</summary>
        public string? DisplayIP => string.IsNullOrEmpty(session.Address) ? null : session.IP;

        public string GetLastSeenOn(DateTimeOffset utcNow, IStringLocalizer<AppStrings> localizer, TimeZoneService timeZoneService)
        {
            return utcNow - session.RenewedOnDateTimeOffset < TimeSpan.FromMinutes(5) ? localizer[nameof(AppStrings.Online)]
                        : utcNow - session.RenewedOnDateTimeOffset < TimeSpan.FromMinutes(15) ? localizer[nameof(AppStrings.Recently)]
                        : timeZoneService.ToLocalTime(session.RenewedOnDateTimeOffset).ToString("g");
        }

        public BitPersonaPresence GetPresence(DateTimeOffset utcNow) => UserPresence.Of(session.RenewedOnDateTimeOffset, utcNow);

        //#if (signalR == true || notification == true)
        /// <summary>Shown read-only: only the device itself changes it, through AppMenu's switch.</summary>
        public string GetNotificationStatusTitle(IStringLocalizer<AppStrings> localizer)
        {
            return session.NotificationStatus is UserSessionNotificationStatus.Allowed
                ? localizer[nameof(AppStrings.SessionNotificationsAllowedTitle)]
                : localizer[nameof(AppStrings.SessionNotificationsMutedTitle)];
        }
        //#endif

        /// <summary>What ends the session, with the device's or the application's name, as a list has many of them.</summary>
        public string GetRevokeTitle(IStringLocalizer<AppStrings> localizer)
        {
            return session.IsAuthorizedApplication
                ? $"{localizer[nameof(AppStrings.OAuthClientRevokeAccess)]}: {session.ApplicationName}"
                : localizer[nameof(AppStrings.SignOutOfDevice), session.DeviceInfo ?? session.DisplayAddress ?? ""];
        }

        /// <summary>What the authorized application may do, from the scopes it was granted.</summary>
        public IEnumerable<string> ScopeDescriptions(IStringLocalizer<AppStrings> localizer)
        {
            return (session.OAuthScope ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(scope => scope switch
            {
                OAuthScopes.DevMcp => localizer[nameof(AppStrings.OAuthScopeDevMcpShortDescription)].ToString(),
                OAuthScopes.BitFabric => localizer[nameof(AppStrings.OAuthScopeBitFabricShortDescription)].ToString(),
                //#if (signalR == true)
                OAuthScopes.Chat => localizer[nameof(AppStrings.OAuthScopeChatShortDescription)].ToString(),
                //#endif
                _ => scope
            });
        }
    }

    /// <summary>
    /// The session's <see cref="UserSessionDto.DeviceInfo"/> is the device the server names it by (See
    /// HttpRequestExtensions.GetDeviceInfo): "App on" and the device an app describes (Google Android 16, Apple iOS 26.1,
    /// Dell Inc. WinUI 10.0.26100, Microsoft Windows 10.0.26100, Linux Ubuntu 26.04 LTS), or a browser and its OS, such
    /// as Chrome on Windows or Safari on iPhone.
    /// </summary>
    private static string GetOsImage(string? deviceInfo)
    {
        if (string.IsNullOrWhiteSpace(deviceInfo)) return "unknown.png";

        if (AndroidRegex().IsMatch(deviceInfo)) return "android.png";

        if (WindowsRegex().IsMatch(deviceInfo)) return "windows.png";

        if (AppleRegex().IsMatch(deviceInfo)) return "apple.png";

        if (LinuxRegex().IsMatch(deviceInfo)) return "linux.png";

        return "unknown.png";
    }

    [GeneratedRegex(@"\bAndroid\b", RegexOptions.IgnoreCase)]
    private static partial Regex AndroidRegex();

    [GeneratedRegex(@"\b(Windows|WinUI|Win32|Win64)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WindowsRegex();

    [GeneratedRegex(@"\b(iOS|iPadOS|iPhone|iPad|macOS|Mac OS|MacCatalyst|Macintosh|Apple)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AppleRegex();

    [GeneratedRegex(@"\b(Linux|GNU|Ubuntu|Kubuntu|Xubuntu|Lubuntu|Mint|Debian|Fedora|CentOS|Red Hat|RHEL|SUSE|openSUSE|Gentoo|Manjaro|Arch|elementary|Pop!_OS|Zorin|Deepin|Mageia|Slackware|NixOS|Alpine|Rocky|AlmaLinux)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LinuxRegex();
}
