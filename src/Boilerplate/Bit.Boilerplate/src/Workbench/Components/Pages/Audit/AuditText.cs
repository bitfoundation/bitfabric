using Boilerplate.Workbench.Components.Pages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>How the activity log names an action, a kind of item and a moment, the same on its three places.</summary>
public static class AuditText
{
    public static string ActionLabel(IStringLocalizer localizer, AuditAction action) => action switch
    {
        AuditAction.Created => localizer["Added"],
        AuditAction.Updated => localizer["Changed"],
        AuditAction.Deleted => localizer["Deleted"],
        AuditAction.SignedIn => localizer["Signed in"],
        AuditAction.SignInFailed => localizer["Failed sign-in"],
        AuditAction.PasswordChanged => localizer["Changed password"],
        AuditAction.TwoFactorEnabled => localizer["Turned on two-factor"],
        AuditAction.SessionRevoked => localizer["Ended a session"],
        AuditAction.FeatureGranted => localizer["Granted a feature"],
        AuditAction.MemberAdded => localizer["Added a member"],
        AuditAction.PersonalDataExported => localizer["Exported personal data"],
        _ => action.ToString()
    };

    /// <summary>The verb that starts a sentence about an item, such as "Granted a feature to user group early-adopters".</summary>
    public static string SentenceVerb(IStringLocalizer localizer, AuditAction action) => action switch
    {
        AuditAction.FeatureGranted => localizer["Granted a feature to"],
        AuditAction.MemberAdded => localizer["Added a member to"],
        _ => ActionLabel(localizer, action)
    };

    /// <summary>What someone else did to the reader's account, after their name: "Saleh ended your session".</summary>
    public static string DoneToYou(IStringLocalizer localizer, AuditAction action) => action switch
    {
        AuditAction.SessionRevoked => localizer["ended your session"],
        AuditAction.PersonalDataExported => localizer["exported your personal data"],
        AuditAction.MemberAdded => localizer["added you to user group"],
        AuditAction.FeatureGranted => localizer["granted you a feature"],
        _ => ActionLabel(localizer, action).ToLowerInvariant()
    };

    public static string KindLabel(IStringLocalizer localizer, AuditItemKind kind) => kind switch
    {
        AuditItemKind.Product => localizer["Product"],
        AuditItemKind.Category => localizer["Category"],
        AuditItemKind.UserGroup => localizer["User group"],
        AuditItemKind.User => localizer["User"],
        AuditItemKind.Account => localizer["Account"],
        _ => kind.ToString()
    };

    public static string ActionIcon(AuditAction action) => action switch
    {
        AuditAction.Created => BitIconName.Add,
        AuditAction.Updated => BitIconName.Edit,
        AuditAction.Deleted => BitIconName.Delete,
        AuditAction.SignedIn => BitIconName.Signin,
        AuditAction.SignInFailed => BitIconName.UserWarning,
        AuditAction.PasswordChanged => BitIconName.PasswordField,
        AuditAction.TwoFactorEnabled => BitIconName.Shield,
        AuditAction.SessionRevoked => BitIconName.SignOut,
        AuditAction.FeatureGranted => BitIconName.Permissions,
        AuditAction.MemberAdded => BitIconName.AddFriend,
        AuditAction.PersonalDataExported => BitIconName.Download,
        _ => BitIconName.History
    };

    public static string KindIcon(AuditItemKind kind) => kind switch
    {
        AuditItemKind.Product => BitIconName.Product,
        AuditItemKind.Category => BitIconName.Tag,
        AuditItemKind.UserGroup => BitIconName.People,
        AuditItemKind.User => BitIconName.Contact,
        _ => BitIconName.Lock
    };

    /// <summary>The tag's color: an addition, a change, a removal or an account event.</summary>
    public static BitColor ActionColor(AuditAction action) => action switch
    {
        AuditAction.Created or AuditAction.MemberAdded or AuditAction.FeatureGranted => BitColor.Success,
        AuditAction.Deleted or AuditAction.SessionRevoked => BitColor.Error,
        AuditAction.Updated or AuditAction.PersonalDataExported => BitColor.Info,
        AuditAction.SignInFailed => BitColor.Warning,
        _ => BitColor.Tertiary
    };

    /// <summary>"Today", "Yesterday" or the day's date.</summary>
    public static string Day(IStringLocalizer localizer, DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.LocalDateTime);
        var today = DateOnly.FromDateTime(DateTime.Now);

        if (day == today)
            return localizer["Today"];

        if (day == today.AddDays(-1))
            return localizer["Yesterday"];

        return at.LocalDateTime.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
    }

    public static string Time(DateTimeOffset at) => at.LocalDateTime.ToString("HH:mm", CultureInfo.CurrentCulture);

    public static string Exact(DateTimeOffset at) => at.LocalDateTime.ToString("dddd, d MMMM yyyy, HH:mm", CultureInfo.CurrentCulture);

    /// <summary>The first change in a few words, such as "Price: $42,990 → $39,990", for a grid's cell.</summary>
    public static string Summary(IStringLocalizer localizer, AuditEntry entry)
    {
        if (entry.Changes.Length == 0)
            return "";

        var first = entry.Changes[0];
        var text = (first.Before, first.After) switch
        {
            (null, null) => first.Field,
            (null, var after) => $"{first.Field}: {after}",
            (var before, null) => $"{first.Field}: {before}",
            var (before, after) => $"{first.Field}: {before} → {after}"
        };

        return entry.Changes.Length == 1 ? text : $"{text}  {localizer["+{0} more", entry.Changes.Length - 1]}";
    }
}
