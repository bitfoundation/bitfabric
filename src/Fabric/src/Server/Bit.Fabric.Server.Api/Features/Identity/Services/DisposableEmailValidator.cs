using Bit.Bmail;

namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// Refuses an account's email when it is a throwaway address (<see cref="BmailAddress.IsDisposable"/>). Identity runs it each
/// time it creates or updates a user, so a sign up, a sign in that makes the account, an external sign in, an email change
/// and a Team's invitation all meet it. Only a new or changed email is checked, so a later list never locks out an account
/// that already exists.
/// </summary>
public partial class DisposableEmailValidator : IUserValidator<User>
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user)
    {
        if (BmailAddress.IsDisposable(user.Email) is false)
            return Task.FromResult(IdentityResult.Success);

        var entry = dbContext.Entry(user);
        var isNewOrChanged = entry.State is EntityState.Added or EntityState.Detached
                             || string.Equals(entry.Property(u => u.Email).OriginalValue, user.Email, StringComparison.OrdinalIgnoreCase) is false;

        return Task.FromResult(isNewOrChanged
            ? IdentityResult.Failed(new IdentityError { Code = nameof(AppStrings.DisposableEmailNotAllowed), Description = localizer[nameof(AppStrings.DisposableEmailNotAllowed)] })
            : IdentityResult.Success);
    }
}
