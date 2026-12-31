//+:cnd:noEmit
using Microsoft.AspNetCore.RateLimiting;

namespace Boilerplate.Server.Api.Features.Identity;

public partial class IdentityController
{
    [AutoInject] private PhoneService phoneService = default!;

    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SendConfirmPhoneToken(SendPhoneTokenRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        phoneService.EnsureCanSendCode(request.PhoneNumber);
        var user = await userManager.FindByPhoneNumber(request.PhoneNumber!);

        if (user is null || await userManager.IsPhoneNumberConfirmedAsync(user))
        {
            await phoneCodeChannels.Remember(PhoneCodePurpose.ConfirmPhoneNumber, request.PhoneNumber!, code: null, userId: null, cancellationToken);
            return;
        }

        await SendConfirmPhoneToken(user, cancellationToken);
    }

    [HttpPost, Produces<TokenResponseDto>(), EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task ConfirmPhone(ConfirmPhoneRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        var user = await userManager.FindByPhoneNumber(request.PhoneNumber!)
            ?? throw new BadRequestException(nameof(AppStrings.ExpiredToken)).WithData("PhoneNumber", request.PhoneNumber);

        await using var turn = await WaitForTurn(user, cancellationToken);

        var expired = user.PhoneNumberTokenRequestedOn is null ||
                      (TimeProvider.GetUtcNow() - user.PhoneNumberTokenRequestedOn.Value) > AppSettings.Identity.PhoneNumberTokenLifetime;

        if (expired)
            throw new BadRequestException(nameof(AppStrings.ExpiredToken)).WithData("UserId", user.Id);

        if (await userManager.IsLockedOutAsync(user))
        {
            var tryAgainIn = (user.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
            throw new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)]).WithData("UserId", user.Id).WithExtensionData("TryAgainIn", tryAgainIn);
        }

        var tokenIsValid = await userManager.VerifyUserTokenAsync(user, TokenOptions.DefaultPhoneProvider, FormattableString.Invariant($"VerifyPhoneNumber:{request.PhoneNumber},{user.PhoneNumberTokenRequestedOn?.ToUniversalTime()}"), request.Token!);

        if (tokenIsValid is false)
        {
            await userManager.AccessFailedAsync(user);
            throw new BadRequestException(nameof(AppStrings.InvalidToken)).WithData("UserId", user.Id);
        }
        await ((IUserPhoneNumberStore<User>)userStore).SetPhoneNumberConfirmedAsync(user, true, cancellationToken);
        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        await ((IUserLockoutStore<User>)userStore).ResetAccessFailedCountAsync(user, cancellationToken);
        user.PhoneNumberTokenRequestedOn = null; // invalidates phone token
        var updateResult = await userManager.UpdateAsync(user);
        if (updateResult.Succeeded is false)
            throw new ResourceValidationException(updateResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        var (token, _) = await GenerateAutomaticSignInLink(user, returnUrl: null, originalAuthenticationMethod: "Sms");

        await SignIn(new() { PhoneNumber = request.PhoneNumber, Otp = token }, user, cancellationToken);
    }


    private async Task SendConfirmPhoneToken(User user, CancellationToken cancellationToken)
    {
        var tryAgainIn = AppSettings.Identity.PhoneNumberTokenLifetime - (TimeProvider.GetUtcNow() - user.PhoneNumberTokenRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForPhoneNumberTokenRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithData("UserId", user.Id).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        user.PhoneNumberTokenRequestedOn = TimeProvider.GetUtcNow();
        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        var phoneNumber = user.PhoneNumber!;
        var token = await userManager.GenerateUserTokenAsync(user, TokenOptions.DefaultPhoneProvider, FormattableString.Invariant($"VerifyPhoneNumber:{phoneNumber},{user.PhoneNumberTokenRequestedOn?.ToUniversalTime()}"));

        var message = Localizer[nameof(AppStrings.ConfirmPhoneTokenShortText), token];
        var smsMessage = $"{message}{Environment.NewLine}@{HttpContext.Request.GetWebAppUrl().Host} #{token}" /* Web OTP */;
        await phoneService.SendCode(token, smsMessage, phoneNumber, PhoneCodePurpose.ConfirmPhoneNumber, user.Id);
    }
}
