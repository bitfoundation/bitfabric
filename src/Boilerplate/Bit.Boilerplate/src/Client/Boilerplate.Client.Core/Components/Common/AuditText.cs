//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;
using Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// How the activity log names an action, a kind of item, a field and its values, and a moment, the same in Your activity,
/// the activity log and an item's history (See specs/audit-log.md). A row carries the server's own names, such as a field's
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
        //#if (multitenant == true)
        AuditAction.Invited => localizer[nameof(AppStrings.AuditActionInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditActionInvitationTakenBack)],
        //#endif
        //#if (notification == true || signalR == true)
        AuditAction.NotificationSent => localizer[nameof(AppStrings.AuditActionNotificationSent)],
        //#endif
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
        //#if (multitenant == true)
        AuditAction.Invited => localizer[nameof(AppStrings.AuditVerbInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditVerbInvitationTakenBack)],
        //#endif
        //#if (notification == true || signalR == true)
        AuditAction.NotificationSent => localizer[nameof(AppStrings.AuditVerbNotificationSent)],
        //#endif
        _ => ActionLabel(entry)
    };

    /// <summary>A row of an item's history, split around its author's name, which the page sets in bold: "Saleh changed price".</summary>
    public (string Before, string After) HistorySentence(AuditEntryDto entry)
    {
        var format = entry.Action switch
        {
            AuditAction.Created => localizer[nameof(AppStrings.AuditHistoryCreated)].Value,
            AuditAction.Updated => localizer[nameof(AppStrings.AuditHistoryUpdated)].Value,
            AuditAction.Deleted => localizer[nameof(AppStrings.AuditHistoryDeleted)].Value,
            _ => "{0} · " + ActionLabel(entry)
        };

        return Around(format.Replace("{1}", string.Join(ListSeparator, entry.Changes.Select(c => InSentence(FieldLabel(c.Field))))));
    }

    /// <summary>A row of the reader's own activity, split around the item it names: "Changed product Stone vase".</summary>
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
        //#if (multitenant == true)
        AuditAction.Invited => localizer[nameof(AppStrings.AuditDoneToYouInvited)],
        AuditAction.InvitationTakenBack => localizer[nameof(AppStrings.AuditDoneToYouInvitationTakenBack)],
        //#endif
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
        //#if (multitenant == true)
        AuditItemType.Tenant => localizer[nameof(AppStrings.Tenant)],
        //#endif
        //#if (module == "Admin" || module == "Sales")
        AuditItemType.Product => localizer[nameof(AppStrings.AuditItemProduct)],
        AuditItemType.Category => localizer[nameof(AppStrings.Category)],
        //#endif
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
        //#if (multitenant == true)
        AuditAction.Invited => BitIconName.Mail,
        AuditAction.InvitationTakenBack => BitIconName.Undo,
        //#endif
        //#if (notification == true || signalR == true)
        AuditAction.NotificationSent => BitIconName.Send,
        //#endif
        AuditAction.PersonalDataExported => BitIconName.Download,
        AuditAction.Disabled => BitIconName.BlockContact,
        AuditAction.Enabled => BitIconName.Accept,
        AuditAction.Viewed => BitIconName.View,
        AuditAction.DataRead => BitIconName.ReadingMode,
        _ => BitIconName.History
    };

    public static string KindIcon(AuditItemType type) => type switch
    {
        AuditItemType.UserGroup => BitIconName.People,
        AuditItemType.User => BitIconName.Contact,
        AuditItemType.Setting => BitIconName.Settings,
        AuditItemType.BackgroundJob => BitIconName.TaskManager,
        AuditItemType.Table => BitIconName.Table,
        //#if (multitenant == true)
        AuditItemType.Tenant => BitIconName.Org,
        //#endif
        //#if (module == "Admin" || module == "Sales")
        AuditItemType.Product => BitIconName.Product,
        AuditItemType.Category => BitIconName.Tag,
        //#endif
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

    /// <summary>A failed sign-in is the account's own row, whoever tried; any other row without a user is the app's own work.</summary>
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
    /// Where the row's item is shown in the app, or null when it has no page or no longer exists. The page decides itself
    /// whether the user may open it.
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
            //#if (module == "Admin")
            AuditItemType.Product => $"{PageUrls.AddOrEditProduct}/{entry.ItemId}",
            AuditItemType.Category => PageUrls.Categories,
            //#endif
            _ => null
        };
    }

    /// <summary>The activity log, filtered to one item's rows when <paramref name="itemId"/> is given (See ActivityLogPage).</summary>
    public static string ActivityLogUrl(AuditItemType? itemType = null, string? itemId = null, string? itemTitle = null)
    {
        if (itemType is null || string.IsNullOrEmpty(itemId))
            return CultureInfoManager.GetCurrentCultureUrl(PageUrls.ActivityLog);

        var query = new AppQueryStringCollection
        {
            [ItemTypeQueryKey] = itemType.ToString(),
            [ItemIdQueryKey] = itemId,
            [ItemTitleQueryKey] = itemTitle
        };

        return CultureInfoManager.GetCurrentCultureUrl($"{PageUrls.ActivityLog}?{query}");
    }

    /// <summary>Whether a field holds a name, an address, a device or a number Persian shows in Latin digits, like the app's other technical text.</summary>
    public static bool HasLatinDigits(string field) => field is "Session" or "Columns" or "Jobs" or "Email" or "PhoneNumber" or "Color" or "AccentColor" or "LogoId" or "Name" or "Images";

    public const string ItemTypeQueryKey = "itemType";
    public const string ItemIdQueryKey = "itemId";
    public const string ItemTitleQueryKey = "itemTitle";

    /// <summary>A field by the name the app shows it under: the AppStrings key of the same name, such as Price, or a quota's name key.</summary>
    public string FieldLabel(string field) => field switch
    {
        "DescriptionText" => localizer[nameof(AppStrings.Description)],
        "IsActive" => localizer[nameof(AppStrings.Active)],
        "Value" => localizer[nameof(AppStrings.AuditFieldValue)],
        "JobState" => localizer[nameof(AppStrings.AuditFieldJobState)],
        "Jobs" => localizer[nameof(AppStrings.BackgroundJobsTitle)],
        "Columns" => localizer[nameof(AppStrings.AuditFieldColumns)],
        "Rows" => localizer[nameof(AppStrings.AuditFieldRows)],
        "CurrencyIso" or "CurrencySymbol" => localizer[nameof(AppStrings.AuditFieldCurrency)],
        "DomainVerifiedOn" => localizer[nameof(AppStrings.AuditFieldDomainVerifiedOn)],
        //#if (multitenant == true)
        "LogoId" => localizer[nameof(AppStrings.TenantLogo)],
        "AccentColor" => localizer[nameof(AppStrings.TenantAccentColor)],
        "DeletionOn" => localizer[nameof(AppStrings.AuditFieldDeletionOn)],
        //#endif
        "Feature" => localizer[nameof(AppStrings.AuditFieldFeature)],
        "Member" => localizer[nameof(AppStrings.AuditFieldMember)],
        //#if (notification == true || signalR == true)
        "Message" => localizer[nameof(AppStrings.RoleNotificationLabel)],
        "PageUrl" => localizer[nameof(AppStrings.RoleNotificationPageUrlLabel)],
        //#endif
        "Session" => localizer[nameof(AppStrings.AuditFieldSession)],
        "Method" => localizer[nameof(AppStrings.AuditFieldMethod)],
        "SecondFactor" => localizer[nameof(AppStrings.AuditFieldSecondFactor)],
        "Reason" => localizer[nameof(AppStrings.AuditFieldReason)],
        "LockedOut" => localizer[nameof(AppStrings.AuditFieldLockedOut)],
        //#if (module == "Admin" || module == "Sales")
        "Images" => localizer[nameof(AppStrings.ProductPictures)],
        "Summary" => localizer[nameof(AppStrings.ProductSummary)],
        "PreviousPrice" => localizer[nameof(AppStrings.ProductPreviousPrice)],
        "Highlights" => localizer[nameof(AppStrings.ProductHighlights)],
        "Specifications" => localizer[nameof(AppStrings.ProductSpecifications)],
        "StockQuantity" => localizer[nameof(AppStrings.ProductStockQuantity)],
        "DeliveryDays" => localizer[nameof(AppStrings.ProductDeliveryDays)],
        "ReturnDays" => localizer[nameof(AppStrings.ProductReturnDays)],
        "WarrantyMonths" => localizer[nameof(AppStrings.ProductWarranty)],
        "IsPublished" => localizer[nameof(AppStrings.ProductPublished)],
        "IsFeatured" => localizer[nameof(AppStrings.ProductFeatured)],
        "ReviewStatus" => localizer[nameof(AppStrings.ProductReviews)],
        "Review" => localizer[nameof(AppStrings.ProductReview)],
        //#endif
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
            //#if (module == "Admin" || module == "Sales")
            "DeliveryDays" or "ReturnDays" => $"{value} {localizer[nameof(AppStrings.ProductDaysUnit)]}",
            "WarrantyMonths" => $"{value} {localizer[nameof(AppStrings.ProductMonthsUnit)]}",
            "ReviewStatus" => value switch
            {
                "Pending" => localizer[nameof(AppStrings.ProductReviewWaiting)],
                "Approved" => localizer[nameof(AppStrings.ProductReviewApproved)],
                "Rejected" => localizer[nameof(AppStrings.ProductReviewRejected)],
                _ => value
            },
            //#endif
            "Price" or "PreviousPrice" when decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) => price.ToString("#,0.##", CultureInfo.CurrentCulture),
            //#if (multitenant == true)
            // Which picture it is tells the reader nothing; its id's first letters tell one from the next.
            "LogoId" => value.Length > 8 ? value[..8] : value,
            //#endif
            _ when value is "-1" && AppQuotas.All.Any(quota => quota.Name == field) => localizer[nameof(AppStrings.AuditValueUnlimited)],
            _ => value switch
            {
                "true" => localizer[nameof(AppStrings.AuditValueYes)],
                "false" => localizer[nameof(AppStrings.AuditValueNo)],
                _ => value
            }
        };
    }

    /// <summary>The first change in a few words, such as "Price: 42,990 → 39,990", for a grid's cell.</summary>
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

    public string ShortDate(DateTimeOffset at) => Local(at).ToString("d MMMM", CultureInfo.CurrentCulture);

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
