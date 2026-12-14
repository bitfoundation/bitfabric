namespace Boilerplate.Workbench.Components.Pages.Audit.Data;

/// <summary>What was done: a change to an item, or something done to an account.</summary>
public enum AuditAction
{
    Created,
    Updated,
    Deleted,
    SignedIn,
    SignInFailed,
    PasswordChanged,
    TwoFactorEnabled,
    SessionRevoked,
    FeatureGranted,
    MemberAdded,
    PersonalDataExported
}

/// <summary>What kind of thing it was done to.</summary>
public enum AuditItemKind
{
    Product,
    Category,
    UserGroup,
    User,
    Account
}

/// <summary>One field of the item: what it held before and after. A field that had nothing, or has nothing now, is null.</summary>
public sealed record AuditChange(string Field, string? Before, string? After);

/// <summary>Who did it, as they were named when they did it.</summary>
public sealed record AuditActor(string Name, string Email)
{
    public static readonly AuditActor System = new("System", "");

    /// <summary>Whoever tried to sign in and failed: the row is about the account, not about who tried.</summary>
    public static readonly AuditActor Someone = new("Someone", "");

    public bool IsSystem => ReferenceEquals(this, System);

    public bool IsSomeone => ReferenceEquals(this, Someone);
}

/// <summary>
/// One row of the activity log: who did what to which item, when, from which device, and each field it changed. Rows are
/// only ever added. <paramref name="About"/> is the user whose account the row touches, who sees it in their own activity
/// even when someone else did it; <paramref name="Alerted"/> marks a sign-in from an IP the user hadn't signed in from,
/// which sent them an email and a text.
/// </summary>
public sealed record AuditEntry(int Id,
                                DateTimeOffset At,
                                AuditActor Actor,
                                AuditAction Action,
                                AuditItemKind Kind,
                                string? ItemId,
                                string ItemTitle,
                                AuditChange[] Changes,
                                string Device,
                                string Ip,
                                AuditActor? About = null,
                                bool Alerted = false)
{
    public bool IsAccountEvent => Kind is AuditItemKind.Account;
}

/// <summary>A product of the sample catalog the Products page shows.</summary>
public sealed record AuditProduct(string Id, string Name, string Category, decimal Price);
