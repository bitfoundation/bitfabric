namespace Boilerplate.Server.Api.Features.Identity.Services;

public partial class AppIdentityErrorDescriber : IdentityErrorDescriber
{
    [AutoInject] IStringLocalizer<AppStrings> localizer = default!;

    IdentityError CreateIdentityError(string code, params object[] args)
    {
        return new()
        {
            Code = code,
            Description = TryLocalize(code, args)
        };
    }

    string TryLocalize(string code, params object[] args)
    {
        try
        {
            return localizer[code, args];
        }
        catch (FormatException)
        {
            return localizer[code];
        }
    }

    public override IdentityError ConcurrencyFailure() => CreateIdentityError(nameof(AppStrings.ConcurrencyFailure));

    public override IdentityError DuplicateEmail(string email) => CreateIdentityError(nameof(AppStrings.DuplicateEmail), email);

    public override IdentityError DuplicateRoleName(string role) => CreateIdentityError(nameof(AppStrings.DuplicateRoleName), role);

    public override IdentityError DuplicateUserName(string userName) => CreateIdentityError(nameof(AppStrings.DuplicateUserName), userName);

    public override IdentityError InvalidEmail(string? email) => CreateIdentityError(nameof(AppStrings.InvalidEmail), email ?? string.Empty);

    public override IdentityError InvalidRoleName(string? role) => CreateIdentityError(nameof(AppStrings.InvalidRoleName), role ?? string.Empty);

    public override IdentityError InvalidToken() => CreateIdentityError(nameof(AppStrings.InvalidToken));

    public override IdentityError InvalidUserName(string? userName) => CreateIdentityError(nameof(AppStrings.InvalidUserName), userName ?? string.Empty);

    public override IdentityError LoginAlreadyAssociated() => CreateIdentityError(nameof(AppStrings.LoginAlreadyAssociated));

    public override IdentityError PasswordMismatch() => CreateIdentityError(nameof(AppStrings.PasswordMismatch));

    public override IdentityError PasswordRequiresDigit() => CreateIdentityError(nameof(AppStrings.PasswordRequiresDigit));

    public override IdentityError PasswordRequiresLower() => CreateIdentityError(nameof(AppStrings.PasswordRequiresLower));

    public override IdentityError PasswordRequiresNonAlphanumeric() => CreateIdentityError(nameof(AppStrings.PasswordRequiresNonAlphanumeric));

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => CreateIdentityError(nameof(AppStrings.PasswordRequiresUniqueChars), uniqueChars);

    public override IdentityError PasswordRequiresUpper() => CreateIdentityError(nameof(AppStrings.PasswordRequiresUpper));

    public override IdentityError PasswordTooShort(int length) => CreateIdentityError(nameof(AppStrings.PasswordTooShort), length);

    public override IdentityError RecoveryCodeRedemptionFailed() => CreateIdentityError(nameof(AppStrings.RecoveryCodeRedemptionFailed));

    public override IdentityError UserAlreadyHasPassword() => CreateIdentityError(nameof(AppStrings.UserAlreadyHasPassword));

    public override IdentityError UserAlreadyInRole(string role) => CreateIdentityError(nameof(AppStrings.UserAlreadyInRole), role);

    public override IdentityError UserLockoutNotEnabled() => CreateIdentityError(nameof(AppStrings.UserLockoutNotEnabled));

    public override IdentityError UserNotInRole(string role) => CreateIdentityError(nameof(AppStrings.UserNotInRole), role);

    public override IdentityError DefaultError() => CreateIdentityError(nameof(AppStrings.DefaultError));
}
