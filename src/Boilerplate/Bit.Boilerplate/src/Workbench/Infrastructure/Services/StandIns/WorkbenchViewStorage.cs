//+:cnd:noEmit
using System.Text.Json;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The app's storage in a view: the browser's, through <see cref="WorkbenchStorageService"/>, except what each view keeps for
/// itself, as every view shares the browser's storage:
/// <list type="bullet">
/// <item>What the app keeps on the device, such as the notifications choice (See NotificationPreferenceService), the time zone,
/// the privacy consents (See ConsentService) or the dashboard's layout, saved with the view in <see cref="WorkbenchDeviceStore"/>,
/// so two views compared side by side can show a device with notifications off and one with them on, and a reload and a
/// screenshot keep what was chosen and arranged.</item>
/// <item>The sign-in's tokens and accounts (See IAuthTokenProvider.IsTokenStorageKey), in memory, so the app's AuthManager
/// runs as on a signed-in device: a signed-in view has a refresh token, <see cref="RefreshToken"/>, which the Workbench's
/// identity stand-in accepts, and nothing the app stores in their place reaches the browser. A view with several accounts
/// has the other demo users' sessions too. When the app switches to one of them or signs out, the view's sign-in follows.</item>
/// </list>
/// </summary>
public sealed class WorkbenchViewStorage(WorkbenchStorageService browserStorage,
                                         WorkbenchScenarioState scenarioState,
                                         WorkbenchScenarioReporter scenarioReporter,
                                         WorkbenchDeviceStore deviceStore,
                                         IStringLocalizer<WorkbenchStrings> localizer) : IStorageService
{
    /// <summary>The refresh token of a signed-in view.</summary>
    public const string RefreshToken = "workbench";

    private const string RefreshTokenKey = "refresh_token";

    private const string AccessTokenKey = "access_token";

    private const string OtherSessionsKey = "user_sessions";

    /// <summary>The keys the app keeps on the device, which each view keeps for itself.</summary>
    private static readonly string[] deviceKeys =
    [
        // NotificationPreferenceService's
        "NotificationsEnabled",
        // TimeZoneService's
        "time-zone",
        // ConsentService's
        "consent",
        //#if (module == "Admin")
        // DashboardPage's widget layout
        "dashboard-widgets",
        //#endif
    ];

    private readonly Dictionary<string, (string? Value, bool Persistent)> signInItems = [];

    /// <summary>Who the sign-in items belong to: another user or a sign-in from the inspector starts them over.</summary>
    private (WorkbenchAuthState Auth, int User)? signIn;

    private static bool IsDeviceItem(string key) => deviceKeys.Contains(key, StringComparer.Ordinal)
        //#if (offlineDb == true)
        || key.StartsWith("offline_changes_", StringComparison.Ordinal) // OfflineDb's
                                                                        //#endif
        ;

    private bool IsSignInItem(string key)
    {
        if (IAuthTokenProvider.IsTokenStorageKey(key) is false)
            return false;

        FollowTheSignIn();
        return true;
    }

    /// <summary>Starts the sign-in items over when they were kept for another sign-in than the view's.</summary>
    private void FollowTheSignIn()
    {
        var current = (scenarioState.Scenario.Auth, scenarioState.Scenario.User);

        if (signIn != current)
        {
            signIn = current;
            signInItems.Clear();
        }
    }

    public ValueTask<string?> GetItem(string key)
    {
        if (IsDeviceItem(key))
            return ValueTask.FromResult(deviceStore.Items.GetValueOrDefault(key));

        if (IsSignInItem(key) is false)
            return browserStorage.GetItem(key);

        if (signInItems.TryGetValue(key, out var item))
            return ValueTask.FromResult(item.Value);

        return ValueTask.FromResult((key, scenarioState.Scenario.Auth) switch
        {
            (RefreshTokenKey, not WorkbenchAuthState.SignedOut) => RefreshToken,
            (OtherSessionsKey, WorkbenchAuthState.MultiAccount) => JsonSerializer.Serialize(OtherSessions(), IdentityJsonContext.Default.ListDeviceUserSessionDto),
            _ => null
        });
    }

    /// <summary>The other demo users, signed in on this device too.</summary>
    private List<DeviceUserSessionDto> OtherSessions() =>
    [
        .. Enumerable.Range(0, WorkbenchDemoUsers.All.Count).Where(index => index != scenarioState.Scenario.User).Select(index =>
        {
            var (user, _) = SettingsSampleAccount.Sample(index, localizer[WorkbenchDemoUsers.Find(index).NameKey], DateTimeOffset.UtcNow);

            return new DeviceUserSessionDto
            {
                UserId = user.Id,
                Email = user.Email,
                FullName = user.FullName,
                HasProfileImage = user.HasProfileImage,
                Version = user.Version,
                AccessToken = WorkbenchClaims.AccessToken(WorkbenchClaims.Of(scenarioState.Scenario with { User = index }), DateTimeOffset.UtcNow, elevatedUntil: null),
                RefreshToken = RefreshToken,
                RefreshTokenExpiresOn = DateTimeOffset.UtcNow.AddDays(14)
            };
        })
    ];

    public async ValueTask RemoveItem(string key)
    {
        if (IsDeviceItem(key))
        {
            deviceStore.SetItem(key, null);
            return;
        }

        if (IsSignInItem(key) is false)
        {
            await browserStorage.RemoveItem(key);
            return;
        }

        // Kept as removed, so a view the app signed out of has no refresh token any more.
        signInItems[key] = (null, false);

        if (key is AccessTokenKey && scenarioState.Scenario.Auth is not WorkbenchAuthState.SignedOut)
        {
            await scenarioReporter.Report(scenarioState.Scenario with { Auth = WorkbenchAuthState.SignedOut, User = 0 });
        }
    }

    public async ValueTask SetItem(string key, string? value, bool persistent = true)
    {
        if (IsDeviceItem(key))
        {
            deviceStore.SetItem(key, value);
            return;
        }

        if (IsSignInItem(key) is false)
        {
            await browserStorage.SetItem(key, value, persistent);
            return;
        }

        signInItems[key] = (value, persistent);

        if (key is AccessTokenKey && WorkbenchClaims.UserIndexOf(value) is { } user && user != scenarioState.Scenario.User)
        {
            // The view reloads, as what it shows belongs to the account it's signed in as.
            await scenarioReporter.Report(scenarioState.Scenario with { User = user }, isApplied: false);
        }
    }

    public async ValueTask<bool> IsPersistent(string key)
    {
        // What a view keeps for its device counts as kept once made, as the browser keeps it.
        if (IsDeviceItem(key))
            return deviceStore.Items.ContainsKey(key);

        if (IsSignInItem(key) is false)
            return await browserStorage.IsPersistent(key);

        return signInItems.TryGetValue(key, out var item) ? item.Value is not null && item.Persistent : await GetItem(key) is not null;
    }

    public async ValueTask Clear()
    {
        deviceStore.Clear();

        // The removed items below are the view's sign-in's, or the next read would take them for another's and drop them.
        FollowTheSignIn();

        foreach (var key in signInItems.Keys.ToArray())
        {
            signInItems[key] = (null, false);
        }

        signInItems[RefreshTokenKey] = (null, false);
        await browserStorage.Clear();
    }
}
