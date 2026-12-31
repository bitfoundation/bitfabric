//+:cnd:noEmit
namespace Boilerplate.Shared.Features.Audit;

/// <summary>What a row of the activity log says was done. Stored by name, so a member can be added anywhere in the list.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AuditAction>))]
public enum AuditAction
{
    Created,
    Updated,
    Deleted,
    SignedIn,
    SignInFailed,
    PasswordChanged,
    TwoFactorEnabled,
    TwoFactorDisabled,
    SessionRevoked,
    FeatureGranted,
    FeatureRevoked,
    QuotaChanged,
    MemberAdded,
    MemberRemoved,
    //#if (multitenant == true)
    /// <summary>Sent an invitation to a tenant, the first time or again.</summary>
    Invited,
    InvitationTakenBack,
    //#endif
    //#if (notification == true || signalR == true)
    /// <summary>Sent a notification to a user group's members.</summary>
    NotificationSent,
    //#endif
    PersonalDataExported,
    Disabled,
    Enabled,
    /// <summary>Opened what only some may read, such as a background job's arguments.</summary>
    Viewed,
    /// <summary>Read rows of a database table through <c>/dev-mcp</c>.</summary>
    DataRead
}
