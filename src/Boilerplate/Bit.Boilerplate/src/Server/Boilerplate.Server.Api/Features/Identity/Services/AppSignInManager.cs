using Microsoft.AspNetCore.Authentication;

namespace Boilerplate.Server.Api.Features.Identity.Services;

/// <summary>Every way of signing in ends in <see cref="SignInWithClaimsAsync"/>, so this is where a disabled account is refused.</summary>
public partial class AppSignInManager(UserManager<User> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<User> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<User>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<User> confirmation)
    : SignInManager<User>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override Task SignInWithClaimsAsync(User user, AuthenticationProperties? authenticationProperties, IEnumerable<Claim> additionalClaims)
    {
        // Only here, after they proved who they are, so nobody trying addresses learns which ones have an account.
        if (user.DisabledOn is not null)
            throw new BadRequestException(nameof(AppStrings.UserDisabled)).WithData("UserId", user.Id);

        return base.SignInWithClaimsAsync(user, authenticationProperties, additionalClaims);
    }
}
