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
    PersonalDataExported
}
