//+:cnd:noEmit
using System.Text.Encodings.Web;
using Bit.Bmail;
using QRCoder;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif

namespace Boilerplate.Server.Api.Features.Identity;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class UserController : AppControllerBase, IUserController
{
    [AutoInject] private UrlEncoder urlEncoder = default!;
    [AutoInject] private PhoneService phoneService = default!;
    [AutoInject] private IdentityEmailService emailService = default!;
    [AutoInject] private IUserStore<User> userStore = default!;
    [AutoInject] private UserManager<User> userManager = default!;
    [AutoInject] private IHostEnvironment hostEnvironment = default!;
    [AutoInject] private SignInManager<User> signInManager = default!;
    [AutoInject] private IUserEmailStore<User> userEmailStore = default!;
    [AutoInject] private UserErasureService userErasureService = default!;

    //#if (notification == true)
    [AutoInject] private PushNotificationService pushNotificationService = default!;
    //#endif

    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif

    [HttpGet]
    public async Task<UserDto> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new ResourceNotFoundException();

        return user.Map();
    }

    [HttpGet, EnableQuery]
    public IQueryable<UserSessionDto> GetUserSessions()
    {
        var userId = User.GetUserId();

        return DbContext.UserSessions
            .Where(us => us.UserId == userId)
            .Project()
            .OrderByDescending(us => us.RenewedOn);
    }

    [HttpPost]
    public async Task SignOut(CancellationToken cancellationToken)
    {
        var currentSessionId = User.GetSessionId();

        var userSession = await DbContext.UserSessions
            .FirstOrDefaultAsync(us => us.Id == currentSessionId, cancellationToken) ?? throw new ResourceNotFoundException().WithData("Reason", "User session not found.");

        DbContext.UserSessions.Remove(userSession);
        await DbContext.SaveChangesAsync(cancellationToken);

        await signInManager.SignOutAsync();

        if (IsWebPlatformRequest() is false)
            return;

        HttpContext.Response.Cookies.Delete("access_token", BuildAccessTokenCookieOptions());
    }

    [HttpPost("{id}"), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task RevokeSession(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var currentSessionId = User.GetSessionId();

        if (id == currentSessionId)
            throw new BadRequestException(); // "Call SignOut instead"

        var userSession = await DbContext.UserSessions
            .FirstOrDefaultAsync(us => us.Id == id && us.UserId == userId, cancellationToken) ?? throw new ResourceNotFoundException().WithData("Reason", "User session not found.");

        DbContext.UserSessions.Remove(userSession);
        await DbContext.AuditSessionRevoked(userSession, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        // Check out AppHub's comments for more info.
        await appHubContext.Clients.PublishSessionRevoked([userSession.Id], cancellationToken);
        //#endif
    }

    /// <summary>
    /// The user's own button in Settings, and every change that renews their security stamp, after which this session ends at
    /// its next refresh. An app connected over OAuth keeps its own rules.
    /// </summary>
    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task RevokeOtherSessions(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var currentSessionId = User.GetSessionId();

        var userSessions = await DbContext.RemoveSessions(DbContext.UserSessions.Where(us => us.UserId == userId && us.Id != currentSessionId && us.OAuthGrant == null), cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await appHubContext.Clients.PublishSessionRevoked(userSessions.Select(us => us.Id), cancellationToken);
        //#endif
    }

    [HttpPost]
    public async Task UpdateSession(UpdateUserSessionRequestDto request, CancellationToken cancellationToken)
    {
        // UpdateSession gets called after SignIn, Refresh and client app initialization to update user session info,
        // example scenario would be when user restarts the app after an update or after changing device settings like language.
        // so in server side, we always have the latest info about the user session.

        // The client sends the version as text; anything unrepresentable becomes null.
        var appVersionCode = AppVersionCodes.TryEncode(request.AppVersion);
        var deviceInfo = Request.GetDeviceInfo();

        var affectedRows = await DbContext.UserSessions.Where(us => us.Id == User.GetSessionId()).ExecuteUpdateAsync(us =>
            us.SetProperty(x => x.AppVersionCode, appVersionCode)
                .SetProperty(x => x.DeviceInfo, deviceInfo)
                .SetProperty(x => x.PlatformType, request.PlatformType)
                //#if (signalR == true || notification == true)
                .SetProperty(x => x.NotificationStatus, request.NotificationStatus)
                //#endif
                .SetProperty(x => x.CultureName, request.CultureName), cancellationToken);

        if (affectedRows == 0)
            throw new ResourceNotFoundException();

        // access_token's value must be set to cookies for pre-rendering scenarios.
        // But during SignIn/Refresh calls, the cookie can't be set because the access_token value is not available yet.
        // UpdateSession is a good place to set the access token cookie for web clients.

        if (IsWebPlatformRequest() is false)
            return;

        var accessToken = HttpContext.GetAccessToken() ?? throw new InvalidOperationException("Access token not found.");
        DateTimeOffset expirationTime = DateTimeOffset.FromUnixTimeSeconds(User.GetClaimValue<long>("exp"));

        var cookieOptions = BuildAccessTokenCookieOptions();
        cookieOptions.Expires = expirationTime;

        Response.Cookies.Append("access_token", accessToken, cookieOptions);
    }

    /// <summary>For a browser nobody is signed in to any more, such as after a lock. The session goes on.</summary>
    [HttpPost, AllowAnonymous]
    public async Task DeleteAccessTokenCookie(CancellationToken cancellationToken)
    {
        Response.Cookies.Delete("access_token", BuildAccessTokenCookieOptions());
    }

    [HttpPut]
    public async Task<UserDto> Update(EditUserRequestDto userDto, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new ResourceNotFoundException();

        if (AppSettings.FeatureSwitches.BirthDateAndGender is false)
        {
            // The profile doesn't ask for them, so what is stored stays.
            userDto.BirthDate = user.BirthDate;
            userDto.Gender = user.Gender;
        }

        userDto.Patch(user);

        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(err => new LocalizedString(err.Code, err.Description)).ToArray());

        var updatedUser = await GetCurrentUser(cancellationToken);

        //#if (signalR == true)
        // Notify other sessions of the user that user's info has been updated, so they'll update their UI.
        var currentUserSessionId = User.GetSessionId();
        var userSessionIdsExceptCurrentUserSessionId = await DbContext.UserSessions
            .Where(us => us.UserId == user.Id && us.Id != currentUserSessionId && us.SignalRConnectionId != null)
            .Select(us => us.SignalRConnectionId!)
            .ToArrayAsync(cancellationToken);
        await appHubContext.Clients.Clients(userSessionIdsExceptCurrentUserSessionId).Publish(SharedAppMessages.PROFILE_UPDATED, updatedUser, cancellationToken);
        //#endif

        return updatedUser;
    }

    [HttpPost]
    public async Task ChangePassword(ChangePasswordRequestDto request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        if (await userManager.IsLockedOutAsync(user!))
        {
            var tryAgainIn = (user!.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
            throw new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn);
        }

        var result = await userManager.ChangePasswordAsync(user!, request.OldPassword!, request.NewPassword!);

        if (result.Succeeded is false)
        {
            await userManager.AccessFailedAsync(user!);

            throw new ResourceValidationException(result.Errors.Select(err => new LocalizedString(err.Code, err.Description)).ToArray());
        }

        DbContext.AuditAccount(AuditAction.PasswordChanged, user!);
        await RevokeOtherSessions(cancellationToken);
    }

    /// <summary>
    /// Changing an account identifier (user name, e-mail, phone) takes TWO proofs, and this policy is the first of them:
    /// <list type="number">
    /// <item><b>That you still hold the current account.</b> <see cref="AuthPolicies.ELEVATED_ACCESS"/> is only granted
    /// after the user quotes back a 6-digit code that <see cref="SendElevatedAccessToken"/> sent to the identifiers the
    /// account ALREADY has (its confirmed e-mail / phone). Someone holding only a stolen access token cannot produce it.</item>
    /// <item><b>That you hold the new identifier.</b> <see cref="SendChangeEmailToken"/> /
    /// <see cref="SendChangePhoneNumberToken"/> then send a second code to the NEW address, and
    /// <see cref="ChangeEmail"/> / <see cref="ChangePhoneNumber"/> only apply the change once it comes back.</item>
    /// </list>
    /// Without the first proof the second one is worthless: the attacker picks the new address himself, so his own inbox
    /// is the only thing he has to control - and afterwards every recovery path (password reset, magic-link sign-in, OTP)
    /// points at him. Note the policy sits on the <c>Send*</c> half, so following the e-mailed link to finish the change
    /// does not prompt for a second code. <c>ChangeUserName</c> has no second proof at all, which is why it needs this one.
    /// </summary>
    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task ChangeUserName(ChangeUserNameRequestDto request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());
        var result = await userManager.SetUserNameAsync(user!, request.UserName);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(err => new LocalizedString(err.Code, err.Description)).ToArray());
    }

    /// <inheritdoc cref="ChangeUserName"/>
    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task SendChangeEmailToken(SendEmailTokenRequestDto request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        // Before a code goes out to it; DisposableEmailValidator refuses it again when the change is saved
        if (BmailAddress.IsDisposable(request.Email))
            throw new BadRequestException(Localizer[nameof(AppStrings.DisposableEmailNotAllowed)]);

        await EnsureIdentifierIsAvailable(new() { Email = request.Email }, user!.Id, cancellationToken);

        // How long is still left before another token may be requested. Positive while the caller has to wait, which is
        // what "TryAgainIn" means everywhere else (the lockout exceptions attach the same key as a positive duration).
        var tryAgainIn = AppSettings.Identity.EmailTokenLifetime - (TimeProvider.GetUtcNow() - user.EmailTokenRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForEmailTokenRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        user.EmailTokenRequestedOn = TimeProvider.GetUtcNow();
        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        var token = await userManager.GenerateUserTokenAsync(
            user,
            TokenOptions.DefaultPhoneProvider,
            FormattableString.Invariant($"ChangeEmail:{request.Email},{user.EmailTokenRequestedOn?.ToUniversalTime()}"));

        var link = new Uri(
            HttpContext.Request.GetWebAppUrl(),
            $"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}?email={Uri.EscapeDataString(request.Email!)}&emailToken={Uri.EscapeDataString(token)}&culture={CultureInfo.CurrentUICulture.Name}&{DeviceUserSessionDto.QueryParameter}={user.Id}");

        await emailService.SendEmailToken(user, request.Email!, token, link, cancellationToken);
    }

    [HttpPost]
    public async Task ChangeEmail(ChangeEmailRequestDto request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        var expired = user!.EmailTokenRequestedOn is null ||
                      (TimeProvider.GetUtcNow() - user.EmailTokenRequestedOn.Value) > AppSettings.Identity.EmailTokenLifetime;

        if (expired)
            throw new BadRequestException(nameof(AppStrings.ExpiredToken));

        if (await userManager.IsLockedOutAsync(user))
        {
            var tryAgainIn = (user.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
            throw new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn);
        }

        var tokenIsValid = await userManager.VerifyUserTokenAsync(
            user,
            TokenOptions.DefaultPhoneProvider,
            FormattableString.Invariant($"ChangeEmail:{request.Email},{user.EmailTokenRequestedOn?.ToUniversalTime()}"),
            request.Token!);

        if (tokenIsValid is false)
        {
            await userManager.AccessFailedAsync(user);
            throw new BadRequestException(nameof(AppStrings.InvalidToken));
        }

        await EnsureIdentifierIsAvailable(new() { Email = request.Email }, user.Id, cancellationToken);

        await userEmailStore.SetEmailAsync(user, request.Email, cancellationToken);
        // The token proved the caller controls the new address, so it is confirmed - and the security stamp has to rotate,
        // otherwise changing the account's recovery address leaves every other session alive. UserManager.ChangeEmailAsync
        // does both; the raw store call this endpoint uses (so it can keep the app's own token scheme) does neither.
        await ((IUserEmailStore<User>)userStore).SetEmailConfirmedAsync(user, true, cancellationToken);
        await userManager.UpdateSecurityStampAsync(user);

        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        await ((IUserLockoutStore<User>)userStore).ResetAccessFailedCountAsync(user, cancellationToken);
        user.EmailTokenRequestedOn = null; // invalidates email token
        var updateResult = await userManager.UpdateAsync(user);

        if (updateResult.Succeeded is false)
            throw new ResourceValidationException(updateResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        await RevokeOtherSessions(cancellationToken);
    }

    /// <inheritdoc cref="ChangeUserName"/>
    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task SendChangePhoneNumberToken(SendPhoneTokenRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        await EnsureIdentifierIsAvailable(new() { PhoneNumber = request.PhoneNumber }, user!.Id, cancellationToken);

        // Positive while the caller still has to wait, same as SendChangeEmailToken.
        var tryAgainIn = AppSettings.Identity.PhoneNumberTokenLifetime - (TimeProvider.GetUtcNow() - user.PhoneNumberTokenRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForPhoneNumberTokenRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        user.PhoneNumberTokenRequestedOn = TimeProvider.GetUtcNow();
        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        var token = await userManager.GenerateChangePhoneNumberTokenAsync(user!, request.PhoneNumber!);

        var message = Localizer[nameof(AppStrings.ChangePhoneNumberTokenShortText), token];
        var smsMessage = $"{message}{Environment.NewLine}@{HttpContext.Request.GetWebAppUrl().Host} #{token}" /* Web OTP */;

        await phoneService.SendCode(token, smsMessage, request.PhoneNumber!, PhoneCodePurpose.ChangePhoneNumber, user.Id);
    }

    [HttpPost]
    public async Task ChangePhoneNumber(ChangePhoneNumberRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        var expired = user!.PhoneNumberTokenRequestedOn is null ||
                      (TimeProvider.GetUtcNow() - user.PhoneNumberTokenRequestedOn.Value) > AppSettings.Identity.PhoneNumberTokenLifetime;

        if (expired)
            throw new BadRequestException(nameof(AppStrings.ExpiredToken));

        await EnsureIdentifierIsAvailable(new() { PhoneNumber = request.PhoneNumber }, user.Id, cancellationToken);

        if (await userManager.IsLockedOutAsync(user))
        {
            var tryAgainIn = (user.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
            throw new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn);
        }

        if (await userManager.VerifyChangePhoneNumberTokenAsync(user, request.Token!, request.PhoneNumber!) is false)
        {
            await userManager.AccessFailedAsync(user);
            throw new BadRequestException(nameof(AppStrings.InvalidToken));
        }

        var result = await userManager.ChangePhoneNumberAsync(user, request.PhoneNumber!, request.Token!);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        await ((IUserLockoutStore<User>)userStore).ResetAccessFailedCountAsync(user, cancellationToken);
        user.PhoneNumberTokenRequestedOn = null; // invalidates phone token
        var updateResult = await userManager.UpdateAsync(user);

        if (updateResult.Succeeded is false)
            throw new ResourceValidationException(updateResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        await RevokeOtherSessions(cancellationToken);
    }

    [HttpDelete, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task Delete(CancellationToken cancellationToken)
    {
        if (await userManager.IsLastGlobalAdmin(User.GetUserId(), cancellationToken))
            throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);

        await userErasureService.Erase(User.GetUserId(), exceptSessionId: User.GetSessionId(), cancellationToken);

        await signInManager.SignOutAsync();

        if (IsWebPlatformRequest() is false)
            return;

        HttpContext.Response.Cookies.Delete("access_token", BuildAccessTokenCookieOptions());
    }

#pragma warning disable ASP0018
    [HttpPost, Route("~/api/v{v:apiVersion}/[controller]/2fa")]
#pragma warning restore ASP0018
    public async Task<TwoFactorAuthResponseDto> TwoFactorAuth(TwoFactorAuthRequestDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new ResourceNotFoundException().WithData("Reason", "User not found.");

        // The empty request is a READ - the settings page calls it on every visit to show the status and the recovery-code
        // count - so the endpoint itself can't carry [Authorize(ELEVATED_ACCESS)]. Every change needs elevated access here
        // instead, and so does the shared key: a code made from it is what turns two factor on.
        var isElevated = User.GetElevatedSessionExpiresOn() > TimeProvider.GetUtcNow();

        if ((request.Enable is not null || request.ResetSharedKey || request.ResetRecoveryCodes) && isElevated is false)
            throw new ForbiddenException().WithData("Reason", "Changing two factor authentication settings requires elevated access.");

        if (request.Enable is true)
        {
            if (request.ResetSharedKey)
                throw new BadRequestException(Localizer[nameof(AppStrings.TfaResetSharedKeyError)]);
            else if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
                throw new BadRequestException(Localizer[nameof(AppStrings.TfaEmptyCodeError)]);
            else if (await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, request.TwoFactorCode) is false)
                throw new BadRequestException(Localizer[nameof(AppStrings.TfaInvalidCodeError)]);

            if (user.TwoFactorEnabled is false)
                DbContext.AuditAccount(AuditAction.TwoFactorEnabled, user);
            await userManager.SetTwoFactorEnabledAsync(user, true);
        }
        else if (request.Enable is false || request.ResetSharedKey)
        {
            if (user.TwoFactorEnabled)
                DbContext.AuditAccount(AuditAction.TwoFactorDisabled, user);
            await userManager.SetTwoFactorEnabledAsync(user, false);
        }

        if (request.ResetSharedKey)
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
        }

        if (request.Enable is not null || request.ResetSharedKey)
        {
            await RevokeOtherSessions(cancellationToken);
        }

        string[]? recoveryCodes = null;
        if (request.ResetRecoveryCodes || (request.Enable == true && await userManager.CountRecoveryCodesAsync(user) == 0))
        {
            var recoveryCodesEnumerable = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            recoveryCodes = recoveryCodesEnumerable?.ToArray();
        }

        //if (tfaRequest.ForgetMachine)
        //{
        //    await signInManager.ForgetTwoFactorClientAsync();
        //}

        var unformattedKey = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(unformattedKey))
        {
            IUserAuthenticatorKeyStore<User> userAuthenticatorKeyStore = (IUserAuthenticatorKeyStore<User>)userStore;
            await userAuthenticatorKeyStore.SetAuthenticatorKeyAsync(user,
                userManager.GenerateNewAuthenticatorKey(), cancellationToken);
            await userStore.UpdateAsync(user, cancellationToken);
            unformattedKey = await userManager.GetAuthenticatorKeyAsync(user);

            if (string.IsNullOrWhiteSpace(unformattedKey))
            {
                throw new NotSupportedException("The user manager must produce an authenticator key after reset.");
            }
        }

        var sharedKey = "";
        var qrCodeBase64 = "";
        var authenticatorUri = "";
        var isTwoFactorEnabled = await userManager.GetTwoFactorEnabledAsync(user);
        if (isTwoFactorEnabled is false && isElevated)
        {
            sharedKey = FormatKey(unformattedKey);
            authenticatorUri = GenerateQrCodeUri(user.DisplayName!, unformattedKey);

            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(authenticatorUri, QRCodeGenerator.ECCLevel.Q);

            var qrCode = new Base64QRCode(qrCodeData);
            qrCodeBase64 = qrCode.GetGraphic(20);
        }

        return new TwoFactorAuthResponseDto
        {
            SharedKey = sharedKey,
            AuthenticatorUri = authenticatorUri,
            RecoveryCodes = recoveryCodes,
            RecoveryCodesLeft = recoveryCodes?.Length ?? await userManager.CountRecoveryCodesAsync(user),
            IsTwoFactorEnabled = isTwoFactorEnabled,
            //IsMachineRemembered = await signInManager.IsTwoFactorClientRememberedAsync(user),
            QrCode = qrCodeBase64
        };
    }

    [HttpPost]
    public async Task<ElevatedAccessTokenSentDto> SendElevatedAccessToken(CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        // Positive while the caller still has to wait, same as SendChangeEmailToken.
        var tryAgainIn = AppSettings.Identity.BearerTokenExpiration - (TimeProvider.GetUtcNow() - user!.ElevatedAccessTokenRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForElevatedAccessTokenRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        user.ElevatedAccessTokenRequestedOn = TimeProvider.GetUtcNow();
        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        var currentUserSessionId = User.GetSessionId();

        var token = await userManager.GenerateUserTokenAsync(
            user,
            TokenOptions.DefaultPhoneProvider,
            FormattableString.Invariant($"ElevatedAccess:{currentUserSessionId},{user.ElevatedAccessTokenRequestedOn?.ToUniversalTime()}"));

        List<Task> sendMessagesTasks = [];

        var message = Localizer[nameof(AppStrings.ElevatedAccessTokenShortText), token].ToString();

        // So the prompt names the channels this reached and no others.
        var sentTo = new ElevatedAccessTokenSentDto();

        if (await userManager.IsEmailConfirmedAsync(user))
        {
            sendMessagesTasks.Add(emailService.SendElevatedAccessToken(user, token, cancellationToken));
            sentTo.SentToEmail = true;
        }

        if (await userManager.IsPhoneNumberConfirmedAsync(user))
        {
            var smsMessage = $"{message}{Environment.NewLine}@{HttpContext.Request.GetWebAppUrl().Host} #{token}" /* Web OTP */;
            sendMessagesTasks.Add(phoneService.SendCode(token, smsMessage, user.PhoneNumber!, PhoneCodePurpose.ElevatedAccess, user.Id));
            sentTo.SentToPhoneNumber = true;
        }

        //#if (signalR == true)
        // Check out AppHub's comments for more info.
        var userSessionIdsExceptCurrentUserSessionId = await DbContext.UserSessions
            .Where(us => us.NotificationStatus == UserSessionNotificationStatus.Allowed && us.UserId == user.Id && us.Id != currentUserSessionId && us.Trusted && us.SignalRConnectionId != null)
            .Select(us => us.SignalRConnectionId!)
            .ToArrayAsync(cancellationToken);
        sendMessagesTasks.Add(appHubContext.Clients.Clients(userSessionIdsExceptCurrentUserSessionId).SendAsync(SharedAppMessages.SHOW_MESSAGE, message, null, cancellationToken));

        sentTo.SentToOtherDevices = userSessionIdsExceptCurrentUserSessionId.Length > 0;
        //#endif

        //#if (notification == true)
        var pushTask = pushNotificationService.RequestPush(new()
        {
            Message = message,
            UserRelatedPush = true
        }, customSubscriptionFilter: us => us.UserSession!.UserId == user.Id && us.UserSessionId != currentUserSessionId && us.UserSession.Trusted, cancellationToken: cancellationToken);
        sendMessagesTasks.Add(pushTask);
        //#endif

        await Task.WhenAll(sendMessagesTasks);

        //#if (notification == true)
        // Only what each channel really reached: a trusted session that is offline gets no SignalR message, and one
        // with no live subscription gets no push - naming it anyway sends the user to a device that never rings.
        sentTo.SentToOtherDevices = sentTo.SentToOtherDevices || (await pushTask) > 0;
        //#endif

        return sentTo;
    }

    //#if (signalR == true || notification == true)
    [HttpPost("{enabled}")]
    public async Task SetNotificationEnabled(bool enabled, CancellationToken cancellationToken)
    {
        var userSessionId = User.GetSessionId();

        var userSession = await DbContext.UserSessions
            .FirstOrDefaultAsync(us => us.Id == userSessionId, cancellationToken) ?? throw new ResourceNotFoundException().WithData("Reason", "User session not found.");

        var status = enabled ? UserSessionNotificationStatus.Allowed : UserSessionNotificationStatus.Muted;

        // The welcome notification below follows the change, not the call, so re-storing Allowed sends nothing.
        if (userSession.NotificationStatus == status)
            return;

        userSession.NotificationStatus = status;

        await DbContext.SaveChangesAsync(cancellationToken);

        if (enabled)
        {
            //#if (notification == true)
            // The same welcome push PushNotificationController.TestPushNotificationSetup sends to signed out visitors.
            await pushNotificationService.RequestPush(new()
            {
                Title = Localizer[nameof(AppStrings.TestPushNotificationTitle)],
                Message = Localizer[nameof(AppStrings.TestPushNotificationMessage)],
                PageUrl = PageUrls.PrivacyPolicy,
                UserRelatedPush = true
            }, customSubscriptionFilter: us => us.UserSessionId == userSessionId, cancellationToken: cancellationToken);
            //#endif
            //#if (signalR == true)
            if (userSession.SignalRConnectionId != null)
            {
                await appHubContext.Clients.Client(userSession.SignalRConnectionId).SendAsync(SharedAppMessages.SHOW_MESSAGE, (string)Localizer[nameof(AppStrings.TestRealtimeConnectionMessage)], null, cancellationToken);
            }
            //#endif
        }
    }
    //#endif

    //#if (multitenant == true)
    [HttpGet]
    public async Task<List<TenantDto>> GetTenants(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        // Global admins get all active tenants, so they can switch into any of them; regular users only get the tenants they
        // belong to, including not accepted (invited) ones, so they can accept the invitation by switching into them.
        var isGlobalAdmin = User.HasFeature(AppFeatures.Management.Tenant_Manage_Global);

        var query = isGlobalAdmin
            ? DbContext.Tenants.Where(t => t.IsActive || t.DeletionOn != null)
            : DbContext.Tenants.Where(t => (t.IsActive && t.Memberships.Any(tm => tm.UserId == userId))
                // Its members see that a closed one is closed, and until when an admin can open it again.
                || (t.DeletionOn != null && t.Memberships.Any(tm => tm.UserId == userId && tm.AcceptedOn != null && tm.DisabledOn == null)));

        // The membership is carried over so the client can tell the four states apart: None = the caller has no
        // membership at all (only reachable for a global admin, who is listed every active tenant), Invited = invited but
        // not accepted yet (Accept), Member = accepted (Switch), Disabled = the tenant disabled the caller (neither).
        // Collapsing "no membership" into Invited would put a Leave action on tenants the caller was never a member of,
        // which the server can only answer with a 404.
        var tenants = await query
            .OrderBy(t => t.Name)
            .Select(t => new
            {
                Tenant = t,
                IsMember = t.Memberships.Any(tm => tm.UserId == userId),
                IsDisabled = t.Memberships.Any(tm => tm.UserId == userId && tm.DisabledOn != null),
                AcceptedOn = t.Memberships.Where(tm => tm.UserId == userId).Select(tm => tm.AcceptedOn).FirstOrDefault(),
                IsAdmin = isGlobalAdmin
                    || t.Memberships.Any(tm => tm.UserId == userId && tm.AcceptedOn != null && tm.DisabledOn == null)
                        && DbContext.UserRoles.Any(ur => ur.UserId == userId && ur.TenantId == t.Id && ur.Role!.Name == AppRoles.TenantAdmin),
                // The token holds the features of the tenant the caller is in, so those of the others come from the database.
                CanEdit = isGlobalAdmin
                    || DbContext.UserRoles.Any(ur => ur.UserId == userId && (ur.TenantId == null || ur.TenantId == t.Id)
                        && (ur.Role!.Name == AppRoles.TenantAdmin || ur.Role.Claims.Any(rc => rc.ClaimType == AppClaimTypes.FEATURES && (rc.ClaimValue == AppFeatures.Management.Tenant_Manage || rc.ClaimValue == AppFeatures.Management.AppSettings_Manage))))
                    || DbContext.UserClaims.Any(uc => uc.UserId == userId && (uc.TenantId == null || uc.TenantId == t.Id)
                        && uc.ClaimType == AppClaimTypes.FEATURES && (uc.ClaimValue == AppFeatures.Management.Tenant_Manage || uc.ClaimValue == AppFeatures.Management.AppSettings_Manage))
            })
            .ToListAsync(cancellationToken);

        return [.. tenants.Select(t =>
        {
            var dto = t.Tenant.Map();
            dto.CurrentUserMembershipStatus = t.IsMember is false ? TenantMembershipStatus.None
                : t.IsDisabled ? TenantMembershipStatus.Disabled
                : t.AcceptedOn is null ? TenantMembershipStatus.Invited
                : TenantMembershipStatus.Member;
            dto.CanCurrentUserEdit = t.CanEdit;
            dto.ClosingDays = t.IsAdmin && t.Tenant.Id != TenantConfiguration.FallbackTenantId ? (int)AppSettings.Identity.TenantClosingPeriod.TotalDays : null;
            return dto;
        })];
    }

    /// <summary>
    /// Setting AcceptedOn to null hides the user from the tenant's users list and prevents auto signing into that tenant,
    /// but the user can re-join later by switching into it again, as long as the TenantMembership record exists.
    /// <para>
    /// Leaving a membership that is ALREADY pending deletes it instead, which is how an invitation gets declined. There
    /// is no other way to get rid of one: setting AcceptedOn to null again changes nothing while still reporting success,
    /// and the tenant admin cannot remove it either, because UserManagementController.EnsureUserIsInCurrentTenant only
    /// reaches accepted memberships. Without this, anyone holding Tenant_Manage could pin a tenant card carrying text of
    /// their choosing into an arbitrary user's tenant list, permanently.
    /// </para>
    /// </summary>
    [HttpPost("{tenantId}"), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task LeaveTenant(Guid tenantId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var membership = await DbContext.TenantMemberships
            .Include(tm => tm.Tenant)
            .FirstOrDefaultAsync(tm => tm.UserId == userId && tm.TenantId == tenantId, cancellationToken)
            ?? throw new ResourceNotFoundException().WithData("Reason", "Tenant user not found.");

        // Leaving would take them off the Users page that enables them again, and declining would delete the disabled state.
        if (membership.DisabledOn is not null)
            throw new BadRequestException(Localizer[nameof(AppStrings.UserDisabledInTenant), membership.Tenant!.Title ?? membership.Tenant.Name!]);

        await DbContext.EnsureTenantKeepsAnAdmin(tenantId, userId, User, cancellationToken);

        var isDecliningAPendingInvitation = membership.AcceptedOn is null;

        // The tenant claim gets read from the user session during token refresh (See IdentityController.Refresh),
        // so all of the user's sessions that are signed into this tenant get moved to her next tenant (or none).
        var nextTenantId = await DbContext.TenantMemberships
            .Where(tm => tm.UserId == userId && tm.TenantId != tenantId)
            .SelectTenantToEnter()
            .FirstOrDefaultAsync(cancellationToken);

        await DbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);

            if (isDecliningAPendingInvitation)
            {
                DbContext.TenantMemberships.Remove(membership);
            }
            else
            {
                membership.AcceptedOn = null;
            }

            // Whoever comes back is an ordinary member, since the tenant's admins can't see or change what someone who left still holds.
            DbContext.UserRoles.RemoveRange(await DbContext.UserRoles.Where(ur => ur.UserId == userId && ur.TenantId == tenantId && ur.Role!.Name != AppRoles.Members).ToListAsync(cancellationToken));
            DbContext.UserClaims.RemoveRange(await DbContext.UserClaims.Where(uc => uc.UserId == userId && uc.TenantId == tenantId).ToListAsync(cancellationToken));

            await DbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);

            var grantedSessionIds = DbContext.OAuthGrants.Select(grant => grant.UserSessionId);

            await DbContext.UserSessions
                .Where(us => us.UserId == userId && us.TenantId == tenantId && grantedSessionIds.Contains(us.Id))
                .ExecuteDeleteAsync(cancellationToken);

            await DbContext.UserSessions
                .Where(us => us.UserId == userId && us.TenantId == tenantId)
                .ExecuteUpdateAsync(us => us.SetProperty(s => s.TenantId, nextTenantId).SetProperty(s => s.Privileged, false), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        });

        DbContext.ChangeTracker.AcceptAllChanges();
    }
    //#endif

    /// <summary>A missing or unrecognised X-App-Platform header means "not a web client", not a server fault.</summary>
    private bool IsWebPlatformRequest()
    {
        return HttpContext.Request.GetAppPlatform() is AppPlatformType.Web;
    }

    /// <summary>
    /// The access token cookie's attributes have to be byte-identical between Append and Delete, otherwise the browser
    /// keeps the old cookie. Built in one place so they cannot drift.
    /// </summary>
    /// <remarks>
    /// Why the access token is in a cookie at all: the client keeps it in storage and sends it as a Bearer header, but
    /// PRE-RENDERING happens before any of that exists, so a cookie the browser attaches on its own is the only way
    /// <c>ServerSideAuthTokenProvider</c> can tell who the user is on the first response.
    /// <para>
    /// </para>
    /// </remarks>
    private CookieOptions BuildAccessTokenCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = hostEnvironment.IsDevelopment() is false || Request.IsHttps,
            Path = "/",
            IsEssential = true
        };
    }

    /// <summary>
    /// UserConfiguration puts unique indexes on Email and PhoneNumber, but IdentityOptions.User.RequireUniqueEmail
    /// defaults to false and UserValidator never checks a phone number at all - so without this the write reaches the
    /// database and comes back as a raw DbUpdateException, i.e. a 500 logged at Critical for something the user can fix.
    /// </summary>
    private async Task EnsureIdentifierIsAvailable(IdentityRequestDto identifier, Guid currentUserId, CancellationToken cancellationToken)
    {
        var owner = await userManager.FindUser(identifier);

        if (owner is not null && owner.Id != currentUserId)
            throw new BadRequestException(Localizer[nameof(AppStrings.DuplicateEmailOrPhoneNumber)]);
    }

    private static string FormatKey(string unformattedKey)
    {
        var result = new StringBuilder();
        int currentPosition = 0;
        while (currentPosition + 4 < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition, 4)).Append(' ');
            currentPosition += 4;
        }
        if (currentPosition < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition));
        }

        return result.ToString().ToLowerInvariant();
    }

    private const string AUTHENTICATOR_URI_FORMAT = "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6";
    private string GenerateQrCodeUri(string user, string unformattedKey)
    {
        return string.Format(CultureInfo.InvariantCulture,
        AUTHENTICATOR_URI_FORMAT,
        urlEncoder.Encode("bit platform Boilerplate"),
                             urlEncoder.Encode(user),
                             unformattedKey);
    }
}
