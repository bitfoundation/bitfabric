using Bit.Fabric.Client.Core.Components.Pages.Management.BackgroundJobs;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Client.Core.Components.Common;

/// <summary>
/// How the activity log names an action, a kind of item, a field and its values, and a moment, the same in Your activity and
/// the activity log (See bitfabric-internal/specs/audit-log.md). A row carries the server's own names, such as a field's
/// property name, a feature's constant name or a sign-in method, and this turns each into the words the user reads.
/// </summary>
public sealed class AuditText(IStringLocalizer<AppStrings> localizer, TimeZoneService timeZone, TimeProvider timeProvider, IConfiguration configuration)
{
    public string ActionLabel(AuditEntryDto entry) => IsReset(entry) ? localizer[nameof(AppStrings.AuditActionReset)]
        : IsOwnMembership(entry) ? localizer[entry.Action is AuditAction.MemberAdded ? nameof(AppStrings.AuditActionJoined) : nameof(AppStrings.AuditActionLeft)]
        : ActionLabel(entry.Action);

    public string ActionLabel(AuditAction action) => action switch
    {
        AuditAction.Created => localizer[nameof(AppStrings.AuditActionCreated)],
        AuditAction.Updated => localizer[nameof(AppStrings.AuditActionUpdated)],
        AuditAction.Deleted => localizer[nameof(AppStrings.AuditActionDeleted)],
        AuditAction.SignedIn => localizer[nameof(AppStrings.AuditActionSignedIn)],
        AuditAction.SignInFailed => localizer[nameof(AppStrings.AuditActionSignInFailed)],
        AuditAction.PasswordChanged => localizer[nameof(AppStrings.AuditActionPasswordChanged)],
        AuditAction.TwoFactorEnabled => localizer[nameof(AppStrings.AuditActionTwoFactorEnabled)],
        AuditAction.TwoFactorDisabled => localizer[nameof(AppStrings.AuditActionTwoFactorDisabled)],
        AuditAction.SessionRevoked => localizer[nameof(AppStrings.AuditActionSessionRevoked)],
        AuditAction.FeatureGranted => localizer[nameof(AppStrings.AuditActionFeatureGranted)],
        AuditAction.FeatureRevoked => localizer[nameof(AppStrings.AuditActionFeatureRevoked)],
        AuditAction.QuotaChanged => localizer[nameof(AppStrings.AuditActionQuotaChanged)],
        AuditAction.MemberAdded => localizer[nameof(AppStrings.AuditActionMemberAdded)],
        AuditAction.MemberRemoved => localizer[nameof(AppStrings.AuditActionMemberRemoved)],
        AuditAction.Invited => localizer[nameof(AppStrings.AuditActionInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditActionInvitationTakenBack)],
        AuditAction.NotificationSent => localizer[nameof(AppStrings.AuditActionNotificationSent)],
        AuditAction.PersonalDataExported => localizer[nameof(AppStrings.AuditActionPersonalDataExported)],
        AuditAction.Disabled => localizer[nameof(AppStrings.AuditActionDisabled)],
        AuditAction.Enabled => localizer[nameof(AppStrings.AuditActionEnabled)],
        AuditAction.Viewed => localizer[nameof(AppStrings.AuditActionViewed)],
        AuditAction.DataRead => localizer[nameof(AppStrings.AuditActionDataRead)],
        _ => action.ToString()
    };

    /// <summary>The verb that starts a sentence about an item, such as "Granted a feature to user group early-adopters".</summary>
    public string SentenceVerb(AuditEntryDto entry) => entry.Action switch
    {
        AuditAction.FeatureGranted => localizer[nameof(AppStrings.AuditVerbFeatureGranted)],
        AuditAction.FeatureRevoked => localizer[nameof(AppStrings.AuditVerbFeatureRevoked)],
        AuditAction.QuotaChanged => localizer[nameof(AppStrings.AuditVerbQuotaChanged)],
        AuditAction.MemberAdded when IsOwnMembership(entry) => localizer[nameof(AppStrings.AuditVerbJoined)],
        AuditAction.MemberRemoved when IsOwnMembership(entry) => localizer[nameof(AppStrings.AuditVerbLeft)],
        AuditAction.MemberAdded => localizer[nameof(AppStrings.AuditVerbMemberAdded)],
        AuditAction.MemberRemoved => localizer[nameof(AppStrings.AuditVerbMemberRemoved)],
        AuditAction.Invited => localizer[nameof(AppStrings.AuditVerbInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditVerbInvitationTakenBack)],
        AuditAction.NotificationSent => localizer[nameof(AppStrings.AuditVerbNotificationSent)],
        _ => ActionLabel(entry)
    };

    /// <summary>A row of the reader's own activity, split around the item it names: "Changed project Contoso".</summary>
    public (string Before, string After) YourSentence(AuditEntryDto entry) => Around(IsReset(entry) ? localizer[nameof(AppStrings.AuditYouReset)].Value : entry.Action switch
    {
        AuditAction.Created => localizer[nameof(AppStrings.AuditYouCreated)].Value,
        AuditAction.Updated => localizer[nameof(AppStrings.AuditYouUpdated)].Value,
        AuditAction.Deleted => localizer[nameof(AppStrings.AuditYouDeleted)].Value,
        _ => SentenceVerb(entry) + " {0}"
    });

    private static (string Before, string After) Around(string format)
    {
        var at = format.IndexOf("{0}", StringComparison.Ordinal);
        return at < 0 ? (format, string.Empty) : (format[..at], format[(at + 3)..]);
    }

    private static string ListSeparator => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    {
        "fa" or "ar" => "، ",
        "zh" => "、",
        _ => ", "
    };

    /// <summary>What someone else did to the reader's account, after their name: "Saleh ended your session".</summary>
    public string DoneToYou(AuditAction action) => action switch
    {
        AuditAction.Created => localizer[nameof(AppStrings.AuditDoneToYouCreated)],
        AuditAction.Updated => localizer[nameof(AppStrings.AuditDoneToYouUpdated)],
        AuditAction.SessionRevoked => localizer[nameof(AppStrings.AuditDoneToYouSessionRevoked)],
        AuditAction.PersonalDataExported => localizer[nameof(AppStrings.AuditDoneToYouPersonalDataExported)],
        AuditAction.Disabled => localizer[nameof(AppStrings.AuditDoneToYouDisabled)],
        AuditAction.Enabled => localizer[nameof(AppStrings.AuditDoneToYouEnabled)],
        AuditAction.MemberAdded => localizer[nameof(AppStrings.AuditDoneToYouMemberAdded)],
        AuditAction.MemberRemoved => localizer[nameof(AppStrings.AuditDoneToYouMemberRemoved)],
        AuditAction.Invited => localizer[nameof(AppStrings.AuditDoneToYouInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditDoneToYouInvitationTakenBack)],
        AuditAction.FeatureGranted => localizer[nameof(AppStrings.AuditDoneToYouFeatureGranted)],
        AuditAction.FeatureRevoked => localizer[nameof(AppStrings.AuditDoneToYouFeatureRevoked)],
        AuditAction.QuotaChanged => localizer[nameof(AppStrings.AuditDoneToYouQuotaChanged)],
        _ => ActionLabel(action).ToLower(CultureInfo.CurrentCulture)
    };

    public string KindLabel(AuditItemType type) => type switch
    {
        AuditItemType.Account => localizer[nameof(AppStrings.AuditItemAccount)],
        AuditItemType.User => localizer[nameof(AppStrings.AuditItemUser)],
        AuditItemType.UserGroup => localizer[nameof(AppStrings.AuditItemUserGroup)],
        AuditItemType.Setting => localizer[nameof(AppStrings.AuditItemSetting)],
        AuditItemType.BackgroundJob => localizer[nameof(AppStrings.AuditItemBackgroundJob)],
        AuditItemType.Table => localizer[nameof(AppStrings.AuditItemTable)],
        AuditItemType.Tenant => localizer[nameof(AppStrings.Tenant)],
        AuditItemType.Project => localizer[nameof(AppStrings.MonitoringProject)],
        AuditItemType.Monitoring => localizer[nameof(AppStrings.MonitoringEnvironment)],
        AuditItemType.AlertRoute => localizer[nameof(AppStrings.AuditItemAlertRoute)],
        AuditItemType.MaintenanceWindow => localizer[nameof(AppStrings.AuditItemMaintenanceWindow)],
        AuditItemType.Incident => localizer[nameof(AppStrings.AuditItemIncident)],
        AuditItemType.StatusPage => localizer[nameof(AppStrings.MonitoringStatusPage)],
        AuditItemType.StatusComponent => localizer[nameof(AppStrings.AuditItemStatusComponent)],
        AuditItemType.SlaSettings => localizer[nameof(AppStrings.AuditItemSlaSettings)],
        AuditItemType.ScanSettings => localizer[nameof(AppStrings.AuditItemScanSettings)],
        AuditItemType.License => localizer[nameof(AppStrings.AuditItemLicense)],
        _ => type.ToString()
    };

    public string KindInSentence(AuditItemType type) => InSentence(KindLabel(type));

    /// <summary>A noun inside a sentence: lowercase, except in German, which capitalizes nouns.</summary>
    public static string InSentence(string noun) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is "de" ? noun : noun.ToLower(CultureInfo.CurrentCulture);

    public static string ActionIcon(AuditAction action) => action switch
    {
        AuditAction.Created => BitIconName.Add,
        AuditAction.Updated => BitIconName.Edit,
        AuditAction.Deleted => BitIconName.Delete,
        AuditAction.SignedIn => BitIconName.Signin,
        AuditAction.SignInFailed => BitIconName.UserWarning,
        AuditAction.PasswordChanged => BitIconName.PasswordField,
        AuditAction.TwoFactorEnabled => BitIconName.Shield,
        AuditAction.TwoFactorDisabled => BitIconName.ShieldAlert,
        AuditAction.SessionRevoked => BitIconName.SignOut,
        AuditAction.FeatureGranted => BitIconName.Permissions,
        AuditAction.FeatureRevoked => BitIconName.Blocked,
        AuditAction.QuotaChanged => BitIconName.SpeedHigh,
        AuditAction.MemberAdded => BitIconName.AddFriend,
        AuditAction.MemberRemoved => BitIconName.UserRemove,
        AuditAction.Invited => BitIconName.Mail,
        AuditAction.InvitationTakenBack => BitIconName.Undo,
        AuditAction.NotificationSent => BitIconName.Send,
        AuditAction.PersonalDataExported => BitIconName.Download,
        AuditAction.Disabled => BitIconName.BlockContact,
        AuditAction.Enabled => BitIconName.Accept,
        AuditAction.Viewed => BitIconName.View,
        AuditAction.DataRead => BitIconName.ReadingMode,
        _ => BitIconName.History
    };

    /// <summary>A kind of item by the icon the app shows it under, such as a project page's tab for its parts.</summary>
    public static string KindIcon(AuditItemType type) => type switch
    {
        AuditItemType.UserGroup => BitIconName.People,
        AuditItemType.User => BitIconName.Contact,
        AuditItemType.Setting => BitIconName.Settings,
        AuditItemType.BackgroundJob => BitIconName.TaskManager,
        AuditItemType.Table => BitIconName.Table,
        AuditItemType.Tenant => BitIconName.Org,
        AuditItemType.Project => BitIconName.ProjectCollection,
        AuditItemType.Monitoring => BitIconName.Health,
        AuditItemType.AlertRoute => BitIconName.Ringer,
        AuditItemType.MaintenanceWindow => BitIconName.ConstructionCone,
        AuditItemType.Incident => BitIconName.WarningSolid,
        AuditItemType.StatusPage => BitIconName.Megaphone,
        AuditItemType.StatusComponent => BitIconName.WebComponents,
        AuditItemType.SlaSettings => BitIconName.ReportDocument,
        AuditItemType.ScanSettings => BitIconName.SiteScan,
        AuditItemType.License => BitIconName.Certificate,
        _ => BitIconName.Lock
    };

    /// <summary>The tag's color: an addition, a change, a removal or an account event.</summary>
    public static BitColor ActionColor(AuditAction action) => action switch
    {
        AuditAction.Created or AuditAction.MemberAdded or AuditAction.FeatureGranted or AuditAction.Enabled => BitColor.Success,
        AuditAction.Deleted or AuditAction.SessionRevoked or AuditAction.MemberRemoved or AuditAction.FeatureRevoked or AuditAction.Disabled => BitColor.Error,
        AuditAction.Updated or AuditAction.QuotaChanged or AuditAction.PersonalDataExported or AuditAction.Viewed or AuditAction.DataRead => BitColor.Info,
        AuditAction.SignInFailed or AuditAction.TwoFactorDisabled => BitColor.Warning,
        _ => BitColor.Tertiary
    };

    public static bool IsAccountEvent(AuditEntryDto entry) => entry.ItemType is AuditItemType.Account;

    public static bool IsSignIn(AuditEntryDto entry) => entry.Action is AuditAction.SignedIn or AuditAction.SignInFailed;

    /// <summary>Someone who joined or left by themselves, rather than being added or removed.</summary>
    private static bool IsOwnMembership(AuditEntryDto entry) => entry.Action is AuditAction.MemberAdded or AuditAction.MemberRemoved && entry.UserId is not null && entry.UserId == entry.AboutUserId;

    /// <summary>A setting put back to its default: its saved value is removed, or changed to nothing.</summary>
    public static bool IsReset(AuditEntryDto entry) => entry.ItemType is AuditItemType.Setting
        && (entry.Action is AuditAction.Deleted || (entry.Action is AuditAction.Updated && entry.Changes.All(c => c.After is null)));

    /// <summary>A failed sign-in is the account's own row, whoever tried; any other row without a user is bit Fabric's own work.</summary>
    public static bool IsBySomeone(AuditEntryDto entry) => entry.UserId is null && entry.Action is AuditAction.SignInFailed;

    public static bool IsBySystem(AuditEntryDto entry) => entry.UserId is null && IsBySomeone(entry) is false;

    public string WhoName(AuditEntryDto entry)
    {
        if (IsBySomeone(entry))
            return localizer[nameof(AppStrings.AuditSomeone)];

        if (IsBySystem(entry))
            return localizer[nameof(AppStrings.AuditSystem)];

        return entry.UserName ?? localizer[nameof(AppStrings.AuditDeletedUser)];
    }

    /// <summary>The item's name when the row was written; a setting's is the name the App settings page shows it under.</summary>
    public string ItemTitle(AuditEntryDto entry)
    {
        if (entry.ItemType is AuditItemType.Setting)
        {
            if (entry.ItemId is { } key && (configuration.SavedAppSettings?.Find(key) ?? AppSettingsCatalog.Find(typeof(SharedSettings), key)) is { } setting)
                return localizer[setting.Attribute.Name];

            // The server's settings aren't on the client; their rows carry the AppStrings key of the name where they can.
            if ((entry.ItemTitle ?? entry.ItemId) is { Length: > 0 } title)
                return localizer[title];
        }

        return entry.ItemTitle ?? entry.ItemId ?? string.Empty;
    }

    /// <summary>
    /// Where the row's item is shown in the app, or null when it has no page of its own, or no longer exists. The page decides
    /// itself whether the user may open it. A project's parts, such as its alert routes, are known by their own id, not the
    /// project's, so the project page they're on can't be named.
    /// </summary>
    public static string? ItemUrl(AuditEntryDto entry)
    {
        if ((entry.Action is AuditAction.Deleted && IsReset(entry) is false) || string.IsNullOrEmpty(entry.ItemId))
            return null;

        return entry.ItemType switch
        {
            AuditItemType.User => $"{PageUrls.Users}?id={entry.ItemId}",
            AuditItemType.UserGroup => $"{PageUrls.Roles}?id={entry.ItemId}",
            AuditItemType.Setting => PageUrls.AppSettings,
            AuditItemType.BackgroundJob => PageUrls.BackgroundJobs,
            AuditItemType.Tenant => PageUrls.ManageMyTenants,
            AuditItemType.Project => $"{PageUrls.Projects}/{entry.ItemId}",
            AuditItemType.License => PageUrls.Licenses,
            _ => null
        };
    }

    /// <summary>Whether a field holds a name, an address, an id or a color Persian shows in Latin digits, like the app's other technical text.</summary>
    public static bool HasLatinDigits(string field) => field is "Session" or "Columns" or "Jobs" or "Email" or "PhoneNumber" or "AccentColor" or "Address" or "WebsiteUrl"
        or "Slug" or "CustomHostname" or "SupportAddress" or "TimeZoneId" or "FirstCommit" or "LogoId" or "Name";

    /// <summary>A field by the name the app shows it under: the label of the page that edits it, the AppStrings key of the same name, such as Email, or a quota's name key.</summary>
    public string FieldLabel(string field) => field switch
    {
        "IsActive" => localizer[nameof(AppStrings.Active)],
        "Value" => localizer[nameof(AppStrings.AuditFieldValue)],
        "JobState" => localizer[nameof(AppStrings.AuditFieldJobState)],
        "Jobs" => localizer[nameof(AppStrings.BackgroundJobsTitle)],
        "Columns" => localizer[nameof(AppStrings.AuditFieldColumns)],
        "Rows" => localizer[nameof(AppStrings.AuditFieldRows)],
        "Feature" => localizer[nameof(AppStrings.AuditFieldFeature)],
        "Member" or "User" => localizer[nameof(AppStrings.AuditFieldMember)],
        "Message" => localizer[nameof(AppStrings.RoleNotificationLabel)],
        "PageUrl" => localizer[nameof(AppStrings.RoleNotificationPageUrlLabel)],
        "Session" => localizer[nameof(AppStrings.AuditFieldSession)],
        "Method" => localizer[nameof(AppStrings.AuditFieldMethod)],
        "SecondFactor" => localizer[nameof(AppStrings.AuditFieldSecondFactor)],
        "Reason" => localizer[nameof(AppStrings.AuditFieldReason)],
        "LockedOut" => localizer[nameof(AppStrings.AuditFieldLockedOut)],
        "LogoId" => localizer[nameof(AppStrings.TeamLogo)],
        "AccentColor" => localizer[nameof(AppStrings.TeamAccentColor)],
        "WebsiteUrl" => localizer[nameof(AppStrings.TeamWebsite)],
        "Project" => localizer[nameof(AppStrings.MonitoringProject)],
        "Monitoring" or "Environment" => localizer[nameof(AppStrings.MonitoringEnvironment)],
        "TimeZoneId" => localizer[nameof(AppStrings.TimeZone)],
        "Locations" => localizer[nameof(AppStrings.MonitoringLocations)],
        "ConnectionStatus" => localizer[nameof(AppStrings.AuditFieldConnection)],
        "Step" => localizer[nameof(AppStrings.AuditFieldStep)],
        "DelayMinutes" => localizer[nameof(AppStrings.MonitoringAfterInMinutes)],
        "Channel" => localizer[nameof(AppStrings.MonitoringHow)],
        "WebhookFormat" => localizer[nameof(AppStrings.AuditFieldWebhookFormat)],
        "StartsAt" => localizer[nameof(AppStrings.AuditFieldStartsAt)],
        "EndsAt" => localizer[nameof(AppStrings.AuditFieldEndsAt)],
        "RepeatsWeekly" => localizer[nameof(AppStrings.MonitoringEveryWeek)],
        "TargetPercent" => localizer[nameof(AppStrings.MonitoringSlaWhatYouPromise)],
        "PartialWeight" => localizer[nameof(AppStrings.MonitoringSlaPartialWeightAriaLabel)],
        "DegradedWeight" => localizer[nameof(AppStrings.MonitoringSlaDegradedWeightAriaLabel)],
        "Credits" => localizer[nameof(AppStrings.MonitoringSlaServiceCreditsInYourContract)],
        "ScanAfterDeployments" => localizer[nameof(AppStrings.MonitoringScanAfterDeployments)],
        "WeeklyScans" => localizer[nameof(AppStrings.MonitoringScanWeekly)],
        "WeeklyEmail" => localizer[nameof(AppStrings.MonitoringScanWeeklyEmail)],
        "Slug" => localizer[nameof(AppStrings.MonitoringItsAddressOnBitFabric)],
        "IsPublished" => localizer[nameof(AppStrings.MonitoringPublished)],
        "ShowsResponseTime" => localizer[nameof(AppStrings.MonitoringShowTypicalResponseTime)],
        "Languages" => localizer[nameof(AppStrings.AuditFieldLanguages)],
        "SupportAddress" => localizer[nameof(AppStrings.MonitoringWhereVisitorsReachSupport)],
        "CustomHostname" => localizer[nameof(AppStrings.MonitoringHostName)],
        "StatusPage" => localizer[nameof(AppStrings.MonitoringStatusPage)],
        "CheckKeys" => localizer[nameof(AppStrings.MonitoringMadeOf)],
        "IsShown" => localizer[nameof(AppStrings.MonitoringShown)],
        "Updates" => localizer[nameof(AppStrings.AuditFieldUpdate)],
        "Plan" => localizer[nameof(AppStrings.AuditFieldPlan)],
        "FirstCommit" => localizer[nameof(AppStrings.LicenseFirstCommit)],
        "ExpiresOn" => localizer[nameof(AppStrings.LicensesUntil)],
        "DeletionOn" => localizer[nameof(AppStrings.AuditFieldDeletionOn)],
        _ => localizer[field]
    };

    /// <summary>A value as the user reads it: a feature by its name, a sign-in method or a reason in words, a yes or a no.</summary>
    public string? Value(string field, string? value)
    {
        if (value is null)
            return null;

        return field switch
        {
            "Feature" => FeatureName(value),
            "JobState" => new BackgroundJobsText(localizer, timeZone, timeProvider).StateLabel(value),
            "Method" => value switch
            {
                "Password" => localizer[nameof(AppStrings.Password)],
                "Email" => localizer[nameof(AppStrings.AuditMethodEmail)],
                "Sms" => localizer[nameof(AppStrings.AuditMethodSms)],
                "Push" => localizer[nameof(AppStrings.AuditMethodPush)],
                "External" => localizer[nameof(AppStrings.AuditMethodExternal)],
                "WebAuthn" => localizer[nameof(AppStrings.AuditMethodWebAuthn)],
                _ => value
            },
            "SecondFactor" => value switch
            {
                "Authenticator" => localizer[nameof(AppStrings.AuditSecondFactorAuthenticator)],
                "Code" => localizer[nameof(AppStrings.AuditSecondFactorCode)],
                "RecoveryCode" => localizer[nameof(AppStrings.TwoFactorRecoveryCode)],
                _ => value
            },
            "Reason" => value switch
            {
                "WrongPassword" => localizer[nameof(AppStrings.AuditReasonWrongPassword)],
                "WrongCode" => localizer[nameof(AppStrings.AuditReasonWrongCode)],
                "WrongTwoFactorCode" => localizer[nameof(AppStrings.AuditReasonWrongTwoFactorCode)],
                "LockedOut" => localizer[nameof(AppStrings.AuditFieldLockedOut)],
                _ => value
            },
            // A location is stored by its code, such as enam.
            "Locations" => string.Join(ListSeparator, value.Split(", ").Select(code => NetworkLocations.Find(code) is { } location ? localizer[location.NameKey].Value : code)),
            "Channel" => value switch
            {
                "Push" => localizer[nameof(AppStrings.MonitoringPush)],
                "Email" => localizer[nameof(AppStrings.Email)],
                "Sms" => localizer[nameof(AppStrings.MonitoringSms)],
                "Webhook" => localizer[nameof(AppStrings.MonitoringWebhook)],
                _ => value
            },
            "WebhookFormat" => value switch
            {
                "Teams" => "Microsoft Teams",
                "Json" => "JSON",
                _ => value
            },
            "StartsAt" or "EndsAt" or "ExpiresOn" => Moment(value),
            "Languages" => string.Join(ListSeparator, value.Split(", ").Select(name => CultureInfoManager.SupportedCultures.FirstOrDefault(sc => sc.Culture.Name == name).DisplayName ?? name)),
            "Updates" => IncidentUpdate(value),
            // Which picture it is tells the reader nothing; its id's first letters tell one from the next.
            "LogoId" => value.Length > 8 ? value[..8] : value,
            _ when value is "-1" && AppQuotas.All.Any(quota => quota.Name == field) => localizer[nameof(AppStrings.AuditValueUnlimited)],
            _ => value switch
            {
                "true" => localizer[nameof(AppStrings.AuditValueYes)],
                "false" => localizer[nameof(AppStrings.AuditValueNo)],
                _ => value
            }
        };
    }

    /// <summary>A moment, which a row keeps in UTC and without its time at midnight (See AppDbContext.Audit.cs on the server), in the reader's time zone.</summary>
    private string Moment(string value) => DateTimeOffset.TryParseExact(value, ["yyyy-MM-dd HH:mm 'UTC'", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
        ? ProjectText.Time(Local(at), "g")
        : value;

    /// <summary>What was posted on an incident, which starts with its phase's own name, such as <c>Identified: We found it</c>.</summary>
    private string IncidentUpdate(string value) => value.Split(": ", 2) is [var phase, var text]
        ? phase switch
        {
            "Investigating" => $"{localizer[nameof(AppStrings.MonitoringInvestigating)]}: {text}",
            "Identified" => $"{localizer[nameof(AppStrings.MonitoringIdentified)]}: {text}",
            "Monitoring" => $"{localizer[nameof(AppStrings.MonitoringMonitoringAFix)]}: {text}",
            "Resolved" => $"{localizer[nameof(AppStrings.MonitoringResolved)]}: {text}",
            _ => value
        }
        : value;

    /// <summary>The first change in a few words, such as "Name: Contoso → Contoso app", for a grid's cell.</summary>
    public string Summary(AuditEntryDto entry)
    {
        if (entry.Changes.Count == 0)
            return string.Empty;

        var text = Describe(entry.Changes[0], isolated: true);

        return entry.Changes.Count == 1 ? text : $"{text}  {localizer[nameof(AppStrings.AuditMoreChanges), entry.Changes.Count - 1]}";
    }

    /// <summary>One change in a line, as the exports write each of a row's changes. <paramref name="isolated"/> is for a page: it
    /// keeps each value in its own direction, so a value such as #CC0000 doesn't scramble in a right-to-left line, and names a
    /// long text's change instead of quoting it.</summary>
    public string Describe(AuditChangeDto change, bool isolated = false)
    {
        var field = FieldLabel(change.Field);

        if (isolated && IsLongText(change))
            return $"{field}: {LongTextChange(change)}";

        return (Isolate(Value(change.Field, change.Before)), Isolate(Value(change.Field, change.After))) switch
        {
            (null, null) => field,
            (null, var after) => $"{field}: {after}",
            (var before, null) => $"{field}: {before}",
            var (before, after) => $"{field}: {before} {Arrow} {after}"
        };

        string? Isolate(string? value) => isolated && value is not null ? $"\u2068{value}\u2069" : value;
    }

    /// <summary>A value too long for a line or of more than one line, such as a description, which a page shows behind "Show changes".</summary>
    public static bool IsLongText(AuditChangeDto change) => IsList(change.Field) is false && (IsLong(change.Before) || IsLong(change.After));

    /// <summary>The columns or the jobs a read names, shown as they are however many they are: nothing was changed or added.</summary>
    private static bool IsList(string field) => field is "Columns" or "Jobs";

    private static bool IsLong(string? value) => value is { Length: > 80 } || value?.Contains('\n') is true;

    /// <summary>What happened to a long text, in a word.</summary>
    public string LongTextChange(AuditChangeDto change) => (change.Before, change.After) switch
    {
        (null, _) => localizer[nameof(AppStrings.AuditActionCreated)],
        (_, null) => localizer[nameof(AppStrings.AuditActionDeleted)],
        _ => localizer[nameof(AppStrings.AuditActionUpdated)]
    };

    /// <summary>From a value to the next, in the direction the reader reads.</summary>
    public static string Arrow => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "←" : "→";

    public DateTimeOffset Local(DateTimeOffset at) => timeZone.ToLocalTime(at);

    /// <summary>"Today", "Yesterday" or the day's date, <paramref name="brief"/> where a narrow column shows it.</summary>
    public string Day(DateTimeOffset at, bool brief = false)
    {
        var day = DateOnly.FromDateTime(Local(at).DateTime);
        var today = DateOnly.FromDateTime(Local(timeProvider.GetUtcNow()).DateTime);

        if (day == today)
            return localizer[nameof(AppStrings.AuditToday)];

        if (day == today.AddDays(-1))
            return localizer[nameof(AppStrings.AuditYesterday)];

        return Local(at).ToString(brief ? "ddd d MMM" : "dddd d MMMM", CultureInfo.CurrentCulture);
    }

    public string Time(DateTimeOffset at) => Local(at).ToString("HH:mm", CultureInfo.CurrentCulture);

    public string Exact(DateTimeOffset at) => $"{Local(at):D} {Time(at)}";

    /// <summary>The start of the day <paramref name="daysAgo"/> days before today in the user's time zone, for the period filters.</summary>
    public DateTimeOffset StartOfDay(int daysAgo)
    {
        var now = Local(timeProvider.GetUtcNow());

        return new DateTimeOffset(now.Date.AddDays(-daysAgo), now.Offset);
    }

    /// <summary>A feature by the name the User groups page shows it under, from its constant's name.</summary>
    private string FeatureName(string name)
    {
        var field = typeof(AppFeatures).GetNestedTypes().Select(group => group.GetField(name)).FirstOrDefault(field => field is not null);

        return field?.GetCustomAttribute<DisplayAttribute>()?.Name is { } key ? localizer[key] : name;
    }
}

/// <summary>What a list of the activity log shows: its placeholder, its rows, its empty state, or its error with Try again.</summary>
public enum AuditListStatus
{
    Loading,
    Ready,
    Empty,
    Failed
}
