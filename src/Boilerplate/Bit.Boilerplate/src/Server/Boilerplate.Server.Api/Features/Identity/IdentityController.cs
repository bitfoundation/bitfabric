//+:cnd:noEmit
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.BearerToken;
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Identity;

[ApiVersion(1)]
[ApiController, AllowAnonymous, RequestSizeLimit(16 * 1024)]
[Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class IdentityController : AppControllerBase, IIdentityController
{
    [AutoInject] private IUserStore<User> userStore = default!;
    [AutoInject] private IUserEmailStore<User> userEmailStore = default!;
    [AutoInject] private UserManager<User> userManager = default!;
    [AutoInject] private SignInManager<User> signInManager = default!;
    [AutoInject] private ILogger<IdentityController> logger = default!;
    [AutoInject] private UserClaimsService userClaimsService = default!;
    [AutoInject] private IUserConfirmation<User> userConfirmation = default!;
    [AutoInject] private IUserPhoneNumberStore<User> userPhoneNumberStore = default!;
    [AutoInject] private IOptionsMonitor<BearerTokenOptions> bearerTokenOptions = default!;
    [AutoInject] private DistributedLockFactory distributedLockFactory = default!;
    [AutoInject] private AppUserClaimsPrincipalFactory userClaimsPrincipalFactory = default!;
    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif
    //#if (notification == true)
    [AutoInject] private PushNotificationService pushNotificationService = default!;
    //#endif

    //#if (captcha == "reCaptcha")
    [AutoInject] private GoogleRecaptchaService googleRecaptchaService = default!;
    //#endif

    /// <summary>
    /// By leveraging summary tags in your controller's actions and DTO properties you can make your codes much easier to maintain.
    /// These comments will also be used in swagger/scalar docs and ui.
    /// </summary>
    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SignUp(SignUpRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        //#if (captcha == "reCaptcha")
        if (await googleRecaptchaService.Verify(request.GoogleRecaptchaResponse, cancellationToken) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.InvalidGoogleRecaptchaResponse)]);
        //#endif

        // Before the lookup, so a closed sign-up answers every address alike and tells no one which have an account.
        EnsureSignUpIsOpen();

        // Attempt to locate an existing user using either their email address or phone number. The enforcement of a unique username policy is integral to the aspnetcore identity framework.
        var existingUser = await userManager.FindUser(new() { Email = request.Email, PhoneNumber = request.PhoneNumber });
        if (existingUser is not null)
        {

            if (await userConfirmation.IsConfirmedAsync(userManager, existingUser) is false)
            {
                await SetUnconfirmedAccountPassword(existingUser, request.Password, cancellationToken);
                try
                {
                    await SendConfirmationToken(existingUser, request.ReturnUrl, cancellationToken);
                }
                catch (TooManyRequestsException) { }
            }
            else
            {
                await ValidatePassword(existingUser, request.Password!);
                _ = userManager.PasswordHasher.HashPassword(existingUser, request.Password!);

                await SendAccountAlreadyExists(existingUser, isEmail: string.IsNullOrWhiteSpace(request.Email) is false, cancellationToken);
            }

            return;
        }

        var userToAdd = new User { LockoutEnabled = true };

        await userStore.SetUserNameAsync(userToAdd, request.UserName!, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.Email) is false)
        {
            await userEmailStore.SetEmailAsync(userToAdd, request.Email!, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(request.PhoneNumber) is false)
        {
            await userPhoneNumberStore.SetPhoneNumberAsync(userToAdd, request.PhoneNumber!, cancellationToken);
        }

        await userManager.CreateUserWithMembersRole(userToAdd, request.Password!);

        await SendConfirmationToken(userToAdd, request.ReturnUrl, cancellationToken);
    }

    [HttpPost, Produces<SignInResponseDto>(), EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SignIn(SignInRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);

        var user = await userManager.FindUser(request);

        // No code was ever sent for an account that doesn't exist, such as a deleted one whose sign-in link is opened later.
        if (user is null && string.IsNullOrWhiteSpace(request.Otp) is false)
            throw new BadRequestException(nameof(AppStrings.ExpiredToken));

        user ??= await CreateUser(request, request.Password); // Check out SignInModalService for more details

        await using var turn = await WaitForTurn(user, cancellationToken);

        await SignIn(request, user, cancellationToken);
    }

    /// <summary>The account a sign-in by a one-time code, a magic link or a password creates for someone who has none, unless sign-up is closed.</summary>
    private async Task<User> CreateUser(IdentityRequestDto request, string? password = null)
    {
        EnsureSignUpIsOpen();

        return await userManager.CreateUserWithMembersRole(request, password);
    }

    /// <summary>Closed sign-up (See <see cref="FeatureSwitches.SignUp"/>) creates no account here; one that exists, such as an invitee's, still signs in.</summary>
    private void EnsureSignUpIsOpen()
    {
        if (AppSettings.FeatureSwitches.SignUp is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.SignUpClosed)]);
    }

    /// <summary>Passwords and codes of one account are checked one after the other, each on the account as the one before left it.</summary>
    private async Task<IAsyncDisposable> WaitForTurn(User user, CancellationToken cancellationToken)
    {
        var turn = await distributedLockFactory($"Boilerplate-Locks-SignIn-{user.Id}").AcquireAsync(TimeSpan.FromSeconds(10), cancellationToken);

        try
        {
            await DbContext.Entry(user).ReloadAsync(cancellationToken);
            return turn;
        }
        catch
        {
            await turn.DisposeAsync();
            throw;
        }
    }

    private async Task SignIn(SignInRequestDto request, User user, CancellationToken cancellationToken)
    {
        signInManager.AuthenticationScheme = IdentityConstants.BearerScheme;

        //#if (multitenant == true)
        var tenantId = await GetTenantId(user.Id, cancellationToken);

        if (tenantId is not null)
        {
            userClaimsPrincipalFactory.SetTenantId(tenantId.Value);
        }
        //#endif

        var userSession = await CreateUserSession(user.Id,
            //#if (multitenant == true)
            tenantId,
            //#endif
            cancellationToken);

        bool isOtpSignIn = string.IsNullOrWhiteSpace(request.Otp) is false;

        // A one-time code, whether mailed, texted, pushed or issued after an external or passkey sign-in, or the second
        // factor proves what the step-up code would ask for; a password alone doesn't.
        if (user.TwoFactorEnabled || isOtpSignIn)
        {
            userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.ELEVATED_SESSION, NewElevatedSessionExpiresOn().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        }

        userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.SESSION_ID, userSession.Id.ToString()));

        var wasLockedOut = await userManager.IsLockedOutAsync(user);

        var (signInResult, firstStepAuthenticationMethod, _) = isOtpSignIn
            ? await signInManager.OtpSignIn(user, request.Otp!)
            : (await signInManager.PasswordSignInAsync(user, request.Password!, isPersistent: false, lockoutOnFailure: true), authenticationMethod: "Password", usedChannels: null);

        if (signInResult.IsNotAllowed && await userConfirmation.IsConfirmedAsync(userManager, user) is false)
        {
            await SetUnconfirmedAccountPassword(user, isOtpSignIn ? null : request.Password, cancellationToken);
            try
            {
                await SendConfirmationToken(user, request.ReturnUrl, cancellationToken);
            }
            catch (TooManyRequestsException) { }
            throw new BadRequestException(Localizer[nameof(AppStrings.UserIsNotConfirmed)]).WithData("UserId", user.Id);
        }

        var failure = isOtpSignIn ? "WrongCode" : "WrongPassword";

        if (signInResult.IsLockedOut)
        {
            if (wasLockedOut is false)
                await RecordFailedSignIn(user, failure, cancellationToken);
            throw UserLockedOutException(user);
        }

        string? secondFactor = null;

        if (signInResult.RequiresTwoFactor)
        {
            if (string.IsNullOrWhiteSpace(request.TwoFactorCode) is false)
            {
                if (wasLockedOut)
                    throw UserLockedOutException(user); // The second step is typed, whatever passed the first.

                failure = "WrongTwoFactorCode";
                (signInResult, secondFactor) = await TwoFactorSignIn(user, request.TwoFactorCode);

                if (signInResult.IsLockedOut)
                {
                    await RecordFailedSignIn(user, failure, cancellationToken);
                    throw UserLockedOutException(user);
                }
            }
            else
            {
                await Response.WriteAsJsonAsync(new SignInResponseDto { RequiresTwoFactor = true }, cancellationToken);
                return;
            }
        }

        if (signInResult.Succeeded is false)
        {
            await RecordFailedSignIn(user, failure, cancellationToken);
            throw new UnauthorizedException(Localizer[nameof(AppStrings.InvalidUserCredentials)]).WithData(new() { { "UserId", user.Id }, { "Identifier", request } });
        }

        userSession.AuthenticationMethod = firstStepAuthenticationMethod;
        // Success with two-factor on means the second step just passed - SignInOrTwoFactorAsync allows no other way.
        userSession.Trusted = user.TwoFactorEnabled || firstStepAuthenticationMethod is "External" or "WebAuthn";

        await DbContext.UserSessions.AddAsync(userSession, cancellationToken);
        user.TwoFactorTokenRequestedOn = null;
        var signInRow = await RecordSignIn(user,
            //#if (multitenant == true)
            tenantId,
            //#endif
            firstStepAuthenticationMethod, secondFactor, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        if (signInRow.Alerted)
            await emailService.InRecipientCulture(user, () => SendNewSignInAlert(user, signInRow, cancellationToken), cancellationToken);

        await EnforcePrivilegedSessionsCap(userSession, cancellationToken);
    }

    private BadRequestException UserLockedOutException(User user)
    {
        var tryAgainIn = (user.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
        return new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)]).WithData("UserId", user.Id).WithExtensionData("TryAgainIn", tryAgainIn);
    }

    /// <summary>The result, and the second factor that passed: a recovery code, the code the app sent, or an authenticator app's.</summary>
    private async Task<(Microsoft.AspNetCore.Identity.SignInResult result, string? secondFactor)> TwoFactorSignIn(User user, string code)
    {
        var result = await signInManager.TwoFactorRecoveryCodeSignInAsync(code);
        string? secondFactor = "RecoveryCode";

        if (result.Succeeded is false)
        {
            var authenticatorProvider = userManager.Options.Tokens.AuthenticatorTokenProvider;

            (result, secondFactor) = await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider, code)
                ? (await signInManager.TwoFactorSignInAsync(TokenOptions.DefaultPhoneProvider, code, false, false), "Code")
                : await userManager.VerifyTwoFactorTokenAsync(user, authenticatorProvider, code)
                    ? (await signInManager.TwoFactorAuthenticatorSignInAsync(code, false, false), "Authenticator")
                    : (await FailedTwoFactorSignIn(user), null);
        }

        if (result.Succeeded is true && user.OtpRequestedOn != null)
        {
            await userManager.ResetAccessFailedCountAsync(user);
            user.OtpRequestedOn = null; // invalidates the OTP
            var updateResult = await userManager.UpdateAsync(user);
            if (updateResult.Succeeded is false)
                throw new ResourceValidationException(updateResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);
        }

        return (result, result.Succeeded ? secondFactor : null);
    }

    /// <summary>
    /// Counts exactly one failed attempt for a two-factor code that matched no provider, mirroring what a single
    /// SignInManager two-factor call would have done.
    /// </summary>
    private async Task<Microsoft.AspNetCore.Identity.SignInResult> FailedTwoFactorSignIn(User user)
    {
        await userManager.AccessFailedAsync(user);

        return await userManager.IsLockedOutAsync(user)
            ? Microsoft.AspNetCore.Identity.SignInResult.LockedOut
            : Microsoft.AspNetCore.Identity.SignInResult.Failed;
    }

    //#if (multitenant == true)
    /// <summary>
    /// The tenant a sign-in enters, and a refresh of a session that has none: the one the user was in last, else the one accepted first.
    /// If none, the claim doesn't get added at all.
    /// Only accepted memberships of active tenants are considered here; invited users can switch into the tenant
    /// afterwards, which accepts the invitation by setting TenantMembership's AcceptedOn.
    /// </summary>
    private async Task<Guid?> GetTenantId(Guid userId, CancellationToken cancellationToken)
    {
        return await DbContext.TenantMemberships
            .Where(tm => tm.UserId == userId)
            .SelectTenantToEnter()
            .FirstOrDefaultAsync(cancellationToken);
    }
    //#endif

    /// <summary>
    /// Creates a user session and adds its ID to the access and refresh tokens, but only if the sign-in is successful <see cref="AppUserClaimsPrincipalFactory.SessionClaims"/>
    /// </summary>
    private async Task<UserSession> CreateUserSession(Guid userId,
        //#if (multitenant == true)
        Guid? tenantId,
        //#endif
        CancellationToken cancellationToken)
    {
        var userSession = new UserSession
        {
            Id = Guid.CreateSequentialGuid(),
            UserId = userId,
            //#if (multitenant == true)
            TenantId = tenantId,
            //#endif
            StartedOn = TimeProvider.GetUtcNow().ToUnixTimeSeconds(),
            IP = HttpContext.Connection.RemoteIpAddress?.ToString(),
            DeviceInfo = Request.GetDeviceInfo(),
            //#if (cloudflare == true)
            Address = Request.GetVisitorLocation()
            //#endif
        };

        await UpdateUserSessionPrivilegeStatus(userSession, cancellationToken);

        return userSession;
    }

    /// <summary>
    /// <inheritdoc cref="AuthPolicies.PRIVILEGED_ACCESS"/>
    /// </summary>
    private async Task UpdateUserSessionPrivilegeStatus(UserSession userSession, CancellationToken cancellationToken)
    {
        var userId = userSession.UserId;

        var maxPrivilegedSessionsClaimValues = await userClaimsService.GetClaimValues<int?>(userId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS, cancellationToken);

        var maxPrivilegedSessionsCount = maxPrivilegedSessionsClaimValues.Max() ?? AppSettings.Identity.MaxPrivilegedSessionsCount;

        var hasUnlimitedPrivilegedSessions = maxPrivilegedSessionsClaimValues.Any(v => v is AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS)
            || maxPrivilegedSessionsCount is AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS;

        if (hasUnlimitedPrivilegedSessions)
        {
            maxPrivilegedSessionsCount = AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS;
        }

        var isPrivileged = hasUnlimitedPrivilegedSessions ||
            userSession.Privileged is true || // Once session gets privileged, it stays privileged until gets deleted (but see Refresh: switching tenant clears it, so it is re-earned under the new tenant's claims).
            await DbContext.UserSessions.CountAsync(us => us.UserId == userSession.UserId && us.Id != userSession.Id && us.Privileged == true, cancellationToken) < maxPrivilegedSessionsCount;

        userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.PRIVILEGED_SESSION, isPrivileged ? "true" : "false"));
        userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.MAX_PRIVILEGED_SESSIONS, maxPrivilegedSessionsCount.ToString(CultureInfo.InvariantCulture)));

        if (isPrivileged && hasUnlimitedPrivilegedSessions is false && userSession.Privileged is false)
        {
            privilegedSessionsCapToEnforce = maxPrivilegedSessionsCount;
        }

        userSession.Privileged = isPrivileged;
    }

    private int? privilegedSessionsCapToEnforce;

    private async Task EnforcePrivilegedSessionsCap(UserSession userSession, CancellationToken cancellationToken)
    {
        if (privilegedSessionsCapToEnforce is not int maxPrivilegedSessionsCount)
            return;

        if (await DbContext.UserSessions.CountAsync(us => us.UserId == userSession.UserId && us.Privileged == true, cancellationToken) <= maxPrivilegedSessionsCount)
            return;

        userSession.Privileged = false;
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The elevated session stays effective only for a short window, which outlives the access token, after which the
    /// <see cref="AuthPolicies.ELEVATED_ACCESS"/> policy is no longer satisfied even if the (now stale) claim is still present.
    /// </summary>
    private DateTimeOffset NewElevatedSessionExpiresOn() => TimeProvider.GetUtcNow().Add(AppSettings.Identity.ElevatedAccessExpiration);

    [HttpPost]
    public async Task<ActionResult<TokenResponseDto>> Refresh(RefreshTokenRequestDto request, CancellationToken cancellationToken)
    {
        UserSession? userSession = null;

        try
        {
            var refreshTokenProtector = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
            var refreshTicket = refreshTokenProtector.Unprotect(request.RefreshToken);

            if (refreshTicket?.Principal?.IsAuthenticated() is not true)
                throw new UnauthorizedException().WithData("Reason", "Refresh token is not authenticated.");

            HttpContext.Items[AppClaimTypes.METHOD] = refreshTicket.Principal.GetClaimValue<string?>(AppClaimTypes.METHOD);

            var securityStamp = refreshTicket.Principal.GetClaimValue<string?>("AspNet.Identity.SecurityStamp") ?? throw new UnauthorizedException().WithData("Reason", "Security stamp is missing.");

            var currentSessionId = refreshTicket.Principal.GetSessionId();
            userSession = await DbContext.UserSessions
                .Include(us => us.User)
                .FirstOrDefaultAsync(us => us.Id == currentSessionId, cancellationToken);

            // Before the missing session, as disabling the user is what deleted it.
            var user = userSession?.User ?? await userManager.FindByIdAsync(refreshTicket.Principal.GetUserId().ToString());

            if (user?.DisabledOn is not null)
                throw new UnauthorizedException(Localizer[nameof(AppStrings.UserDisabled)]).WithData("UserId", user.Id);

            if (userSession is null || user is null)
                throw new UnauthorizedException(Localizer[nameof(AppStrings.SessionNoLongerValidMessage)]).WithData("UserSessionId", currentSessionId); // User session has been deleted.

            if ((refreshTicket.Properties.ExpiresUtc ?? DateTimeOffset.MinValue) < TimeProvider.GetUtcNow())
                throw new UnauthorizedException(Localizer[nameof(AppStrings.SessionNoLongerValidMessage)]).WithData("Reason", "Refresh token is expired.");

            // Refresh token rotation detection: If the refresh token is used more than once, then it means the token has been compromised, so we should reject the request.
            // The first tolerance absorbs the gap between RenewedOn being written here and the replacement token being
            // stamped by AppJwtSecureDataFormat.Protect afterwards. The second one covers a lost rotation response:
            // that client still holds the superseded token, and AuthManager.RefreshToken re-sends the request within
            // seconds, so a rotation that just happened is not yet treated as reuse.
            long issuedAtClaimValue = refreshTicket.Principal.GetClaimValue<long>("iat");
            long lastRotatedOn = userSession.RenewedOn ?? userSession.StartedOn;
            long difference = Math.Abs(issuedAtClaimValue - lastRotatedOn);
            var isRetryOfPreviousToken = difference > 30
                && userSession.PreviousRenewedOn is long previousRotatedOn
                && Math.Abs(issuedAtClaimValue - previousRotatedOn) <= 30
                && (TimeProvider.GetUtcNow().ToUnixTimeSeconds() - lastRotatedOn) <= 10;
            if (difference > 30 && isRetryOfPreviousToken is false)
                throw new UnauthorizedException(Localizer[nameof(AppStrings.SessionNoLongerValidMessage)]).WithData("Reason", "Refresh token rotation detected.");

            if (await signInManager.ValidateSecurityStampAsync(user, securityStamp) is false)
                throw new UnauthorizedException(Localizer[nameof(AppStrings.SessionNoLongerValidMessage)]).WithData("Reason", "Security stamp has been updated (for example after 2fa configuration)");

            var elevatedSessionExpiresOn = refreshTicket.Principal.GetElevatedSessionExpiresOn();

            if (string.IsNullOrWhiteSpace(request.ElevatedAccessToken) is false)
            {
                await using var turn = await WaitForTurn(user, cancellationToken);

                if (await userManager.IsLockedOutAsync(user))
                    throw UserLockedOutException(user);

                var elevatedAccessTokenExpired = user.ElevatedAccessTokenRequestedOn is null ||
                                                 (TimeProvider.GetUtcNow() - user.ElevatedAccessTokenRequestedOn.Value) > AppSettings.Identity.BearerTokenExpiration;

                if (elevatedAccessTokenExpired && user.TwoFactorEnabled is false)
                    throw new BadRequestException(nameof(AppStrings.ExpiredToken)).WithData("UserId", user.Id);

                var tokenIsValid = (elevatedAccessTokenExpired is false
                        && await userManager.VerifyUserTokenAsync(user, TokenOptions.DefaultPhoneProvider, FormattableString.Invariant($"ElevatedAccess:{userSession.Id},{user.ElevatedAccessTokenRequestedOn!.Value.ToUniversalTime()}"), request.ElevatedAccessToken))
                    || (user.TwoFactorEnabled && await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, request.ElevatedAccessToken));
                if (tokenIsValid is false)
                {
                    await userManager.AccessFailedAsync(user);
                    throw new BadRequestException(nameof(AppStrings.InvalidToken)).WithData("UserId", user.Id);
                }
                else
                {
                    user.ElevatedAccessTokenRequestedOn = null; // invalidates token
                    await ((IUserLockoutStore<User>)userStore).ResetAccessFailedCountAsync(user, cancellationToken);
                    elevatedSessionExpiresOn = NewElevatedSessionExpiresOn();
                }
            }

            if (request.WebAuthnClientResponse is not null)
            {
                elevatedSessionExpiresOn = await ElevateByWebAuthn(user, request.WebAuthnClientResponse.Value, cancellationToken);
            }

            //#if (multitenant == true)
            // The tenant claim gets read from the user session (not from the passed refresh token). Being a member is asked for
            // again, as a global admin's session may be in a tenant they are no member of until that right is taken away.
            // Note: There's no need to check the IsActive of the tenant the session is in, because deactivating a tenant
            // revokes all of its signed-in sessions immediately (See TenantManagementController.Update).
            var tenantId = userSession.TenantId;
            TenantMembership? membership = null;

            if ((request.RequestedTenantId ?? tenantId) is Guid tenantToEnter)
            {
                membership = await DbContext.TenantMemberships.Include(tm => tm.Tenant)
                    .FirstOrDefaultAsync(tm => tm.UserId == user.Id && tm.TenantId == tenantToEnter, cancellationToken);

                // An invitation is enough to switch, which accepts it, and not to stay.
                var isMember = membership is { DisabledOn: null } && (membership.AcceptedOn is not null || request.RequestedTenantId is not null);

                if (isMember is false && await ManagesEveryTenant(user.Id, cancellationToken) is false)
                {
                    if (membership?.DisabledOn is not null)
                    {
                        var message = Localizer[nameof(AppStrings.UserDisabledInTenant), membership.Tenant!.Title ?? membership.Tenant.Name!];

                        // Someone asking to switch keeps the session they are in. Otherwise this session is in the tenant itself, saved
                        // by a sign-in or a switch while the tenant was disabling them, so it ends like the others did.
                        throw request.RequestedTenantId is null ? new UnauthorizedException(message) : new BadRequestException(message);
                    }

                    if (request.RequestedTenantId is not null)
                        throw new BadRequestException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]).WithData("Reason", "User doesn't have access to the requested tenant");

                    tenantId = null;
                }
            }

            if (request.RequestedTenantId is Guid requestedTenantId)
            {
                // The user is trying to switch into another tenant.
                if (await DbContext.Tenants.AnyAsync(t => t.Id == requestedTenantId && t.IsActive, cancellationToken) is false)
                    throw new BadRequestException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]).WithData("Reason", "Inactive (or nonexistent) tenants can't be switched into");

                if (membership is not null)
                {
                    membership.LastUsedOn = TimeProvider.GetUtcNow();
                    membership.AcceptedOn ??= membership.LastUsedOn; // The invitation gets accepted the first time the user switches into the tenant.
                }

                tenantId = requestedTenantId;
            }
            else
            {
                // A session opened before its user had any tenant, or in one they may not stay in.
                tenantId ??= await GetTenantId(user.Id, cancellationToken);
            }

            if (tenantId != userSession.TenantId)
            {
                userSession.TenantId = tenantId;

                // The privileged flag is earned against the claims of ONE tenant: a global admin may give a tenant's own
                // user group a higher MAX_PRIVILEGED_SESSIONS (See UserClaimsService.GetClaims). It is also sticky, so
                // without clearing it here a session that became privileged under one tenant's claims keeps it under every
                // other tenant's, once per device. Cleared so it is re-earned below against the tenant the
                // session is actually moving into (See UpdateUserSessionPrivilegeStatus).
                userSession.Privileged = false;
            }

            if (tenantId is not null)
            {
                userClaimsPrincipalFactory.SetTenantId(tenantId.Value);
            }
            //#endif

            if (elevatedSessionExpiresOn is not null)
            {
                userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.ELEVATED_SESSION, elevatedSessionExpiresOn.Value.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
            }

            // SignInManager stamps amr=mfa on the sign-in that completed the second factor, but this method builds its
            // principal from the factory alone, so without carrying it over the fact would be lost on the first refresh
            // - within five minutes, for a claim that describes how the session was established and never stops being true.
            if (refreshTicket.Principal.HasClaim(AppClaimTypes.AMR, "mfa"))
            {
                userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.AMR, "mfa"));
            }

            if (isRetryOfPreviousToken is false)
            {
                userSession.PreviousRenewedOn = lastRotatedOn;
                userSession.RenewedOn = TimeProvider.GetUtcNow().ToUnixTimeSeconds();
            }
            //#if (cloudflare == true)
            (userSession.IP, userSession.Address) = (HttpContext.Connection.RemoteIpAddress?.ToString(), Request.GetVisitorLocation());
            //#else
            userSession.IP = HttpContext.Connection.RemoteIpAddress?.ToString();
            //#endif

            userClaimsPrincipalFactory.SessionClaims.Add(new(AppClaimTypes.SESSION_ID, currentSessionId.ToString()));

            await UpdateUserSessionPrivilegeStatus(userSession, cancellationToken);

            var newPrincipal = await signInManager.CreateUserPrincipalAsync(user!);

            await DbContext.SaveChangesAsync(cancellationToken);

            await EnforcePrivilegedSessionsCap(userSession, cancellationToken);

            return SignIn(newPrincipal, authenticationScheme: IdentityConstants.BearerScheme);
        }
        catch (UnauthorizedException) when (userSession is not null)
        {
            DbContext.UserSessions.Remove(userSession);
            await DbContext.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    //#if (multitenant == true)
    /// <summary>Asked of the database, as the features in a refresh token are the ones the user had when it was issued.</summary>
    private async Task<bool> ManagesEveryTenant(Guid userId, CancellationToken cancellationToken)
    {
        var claims = await userClaimsService.GetClaims(userId, cancellationToken);

        return claims.Any(claim => claim.Type is AppClaimTypes.FEATURES && claim.Value is AppFeatures.Management.Tenant_Manage_Global)
            || AppFeatures.GetRoleImpliedFeatures(role => claims.Any(claim => claim.Type is ClaimTypes.Role && claim.Value == role))
                .Any(feature => feature.Value is AppFeatures.Management.Tenant_Manage_Global);
    }
    //#endif

    [HttpPost]
    public async Task RevokeRefreshToken(RefreshTokenRequestDto request, CancellationToken cancellationToken)
    {
        var refreshTicket = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(request.RefreshToken);

        if (refreshTicket?.Principal?.IsAuthenticated() is not true)
            return;

        var sessionId = refreshTicket.Principal.GetSessionId();

        var userSession = await DbContext.UserSessions.FirstOrDefaultAsync(us => us.Id == sessionId, cancellationToken);

        if (userSession is null)
            return;

        DbContext.UserSessions.Remove(userSession);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// For either otp or magic link
    /// </summary>
    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SendOtp(IdentityRequestDto request, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);
        var user = await userManager.FindUser(request)
                    ?? await CreateUser(request); // Check out SignInModalService for more details

        if (await userConfirmation.IsConfirmedAsync(userManager, user) is false)
        {
            await SetUnconfirmedAccountPassword(user, password: null, cancellationToken);
            await SendConfirmationToken(user, request.ReturnUrl ?? returnUrl, cancellationToken);
            throw new BadRequestException(Localizer[nameof(AppStrings.UserIsNotConfirmed)]).WithData("UserId", user.Id);
        }

        // Only the email has a link beside its code, and a code waits until the lock is over.
        if (await userManager.IsEmailConfirmedAsync(user) is false && await userManager.IsLockedOutAsync(user))
            throw UserLockedOutException(user);

        var tryAgainIn = AppSettings.Identity.OtpTokenLifetime - (TimeProvider.GetUtcNow() - user.OtpRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForCodeRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithData("UserId", user.Id).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        var (_, url) = await GenerateAutomaticSignInLink(user, request.ReturnUrl ?? returnUrl, originalAuthenticationMethod: "Email");

        var link = new Uri(HttpContext.Request.GetWebAppUrl(), url);

        List<Task> sendMessagesTasks = [];

        if (await userManager.IsEmailConfirmedAsync(user))
        {
            sendMessagesTasks.Add(emailService.SendOtp(user, await signInManager.GenerateOtp(user, "Email", isTyped: true), link, cancellationToken));
        }

        if (await userManager.IsPhoneNumberConfirmedAsync(user))
        {
            var token = await signInManager.GenerateOtp(user, "Sms", isTyped: true);
            var message = Localizer[nameof(AppStrings.OtpShortText), token].ToString();
            var smsMessage = $"{message}{Environment.NewLine}@{HttpContext.Request.GetWebAppUrl().Host} #{token}" /* Web OTP */;
            sendMessagesTasks.Add(phoneService.SendCode(token, smsMessage, user.PhoneNumber!, PhoneCodePurpose.SignIn, user.Id));
        }

        //#if (signalR == true || notification == true)
        var pushMessage = Localizer[nameof(AppStrings.OtpShortText), await signInManager.GenerateOtp(user, "Push", isTyped: true)].ToString();
        //#endif

        //#if (signalR == true)
        var userConnectionIds = await DbContext.UserSessions
            .Where(us => us.NotificationStatus == UserSessionNotificationStatus.Allowed && us.UserId == user.Id && us.Trusted && us.SignalRConnectionId != null)
            .Select(us => us.SignalRConnectionId!)
            .ToArrayAsync(cancellationToken);
        sendMessagesTasks.Add(appHubContext.Clients.Clients(userConnectionIds).SendAsync(SharedAppMessages.SHOW_MESSAGE, pushMessage, null, cancellationToken));
        //#endif

        //#if (notification == true)
        sendMessagesTasks.Add(pushNotificationService.RequestPush(new()
        {
            Message = pushMessage,
            UserRelatedPush = true
        }, customSubscriptionFilter: s => s.UserSession!.UserId == user.Id && s.UserSession.Trusted, cancellationToken: cancellationToken));
        //#endif

        await Task.WhenAll(sendMessagesTasks);
    }

    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SendTwoFactorToken(SignInRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);

        var user = await userManager.FindUser(request)
                    ?? throw new BadRequestException().WithData("Identifier", request.ToString());

        await using var turn = await WaitForTurn(user, cancellationToken);

        await SendTwoFactorToken(request, user, cancellationToken);
    }

    private async Task SendTwoFactorToken(SignInRequestDto request, User user, CancellationToken cancellationToken)
    {
        // First, so the answer is the same with two-factor on or off.
        if (await userManager.IsLockedOutAsync(user))
            throw UserLockedOutException(user);

        if (user.TwoFactorEnabled is false)
            throw new BadRequestException().WithData("UserId", user.Id);

        bool isOtpSignIn = string.IsNullOrWhiteSpace(request.Otp) is false;

        var (signInResult, _, usedChannels) = isOtpSignIn
            ? await signInManager.OtpSignIn(user, request.Otp!)
            : (await signInManager.PasswordSignInAsync(user!, request.Password!, isPersistent: false, lockoutOnFailure: true), authenticationMethod: "Password", usedChannels: "Password");

        if (signInResult.RequiresTwoFactor is false)
        {
            if (signInResult.Succeeded is false && signInResult.IsNotAllowed is false)
                await RecordFailedSignIn(user, isOtpSignIn ? "WrongCode" : "WrongPassword", cancellationToken);
            throw signInResult.IsLockedOut ? UserLockedOutException(user) : new BadRequestException().WithData("UserId", user.Id);
        }

        var tryAgainIn = AppSettings.Identity.TwoFactorTokenLifetime - (TimeProvider.GetUtcNow() - user.TwoFactorTokenRequestedOn);

        if (tryAgainIn > TimeSpan.Zero)
            throw new TooManyRequestsException(Localizer[nameof(AppStrings.WaitForCodeRequestResendDelay), tryAgainIn.Value.Humanize(culture: CultureInfo.CurrentUICulture)]).WithData("UserId", user.Id).WithExtensionData("TryAgainIn", tryAgainIn.Value);

        var firstStepChannels = usedChannels!.Split('+');
        var byEmail = firstStepChannels.Contains("Email") is false && await userManager.IsEmailConfirmedAsync(user);
        var bySms = firstStepChannels.Contains("Sms") is false && await userManager.IsPhoneNumberConfirmedAsync(user);
        var byPush = false;
        //#if (signalR == true || notification == true)
        byPush = firstStepChannels.Contains("Push") is false && await DbContext.UserSessions
            .AnyAsync(us => us.UserId == user.Id && us.Trusted && us.NotificationStatus == UserSessionNotificationStatus.Allowed, cancellationToken);
        //#endif

        // Before the wait for another code starts, since none is sent.
        if (byEmail is false && bySms is false && byPush is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.NoOtherWayForTwoFactorToken)]).WithData("UserId", user.Id);

        user.TwoFactorTokenRequestedOn = TimeProvider.GetUtcNow();
        var result = await userManager.UpdateAsync(user);
        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        var token = await userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider);

        List<Task> sendMessagesTasks = [];

        if (byEmail)
        {
            sendMessagesTasks.Add(emailService.SendTwoFactorToken(user, token, cancellationToken));
        }

        var message = Localizer[nameof(AppStrings.TwoFactorTokenShortText), token].ToString();

        if (bySms)
        {
            var smsMessage = $"{message}{Environment.NewLine}@{HttpContext.Request.GetWebAppUrl().Host} #{token}" /* Web OTP */;
            sendMessagesTasks.Add(phoneService.SendCode(token, smsMessage, user.PhoneNumber!, PhoneCodePurpose.TwoFactor, user.Id));
        }

        if (byPush)
        {
            //#if (signalR == true)
            var userConnectionIds = await DbContext.UserSessions
                .Where(us => us.NotificationStatus == UserSessionNotificationStatus.Allowed && us.UserId == user.Id && us.Trusted && us.SignalRConnectionId != null)
                .Select(us => us.SignalRConnectionId!)
                .ToArrayAsync(cancellationToken);
            sendMessagesTasks.Add(appHubContext.Clients.Clients(userConnectionIds).SendAsync(SharedAppMessages.SHOW_MESSAGE, message, null, cancellationToken));
            //#endif
            //#if (notification == true)
            sendMessagesTasks.Add(pushNotificationService.RequestPush(new()
            {
                Message = message,
                UserRelatedPush = true
            }, customSubscriptionFilter: s => s.UserSession!.UserId == user.Id && s.UserSession.Trusted, cancellationToken: cancellationToken));
            //#endif
        }

        await Task.WhenAll(sendMessagesTasks);
    }

    private async Task<(string token, string url)> GenerateAutomaticSignInLink(User user, string? returnUrl, string originalAuthenticationMethod)
    {
        user.OtpRequestedOn = TimeProvider.GetUtcNow();

        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        var token = await signInManager.GenerateOtp(user, originalAuthenticationMethod, isTyped: false);

        var identifier = string.IsNullOrWhiteSpace(user.Email) is false
                            ? $"email={Uri.EscapeDataString(user.Email)}"
                            : $"phoneNumber={Uri.EscapeDataString(user.PhoneNumber!)}";

        var url = $"{PageUrls.SignIn}?otp={Uri.EscapeDataString(token)}&{identifier}&culture={CultureInfo.CurrentUICulture.Name}";

        if (Uri.IsAppRelativeUrl(returnUrl, requireLeadingSlash: false))
        {
            url += $"&return-url={Uri.EscapeDataString(returnUrl)}";
        }

        return (token, url);
    }

    private async Task SendConfirmationToken(User user, string? returnUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.Email) is false)
        {
            await SendConfirmEmailToken(user, returnUrl, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(user.PhoneNumber) is false)
        {
            await SendConfirmPhoneToken(user, cancellationToken);
        }
    }

    private async Task SendAccountAlreadyExists(User user, bool isEmail, CancellationToken cancellationToken)
    {
        if (isEmail ? await userManager.IsEmailConfirmedAsync(user) is false : await userManager.IsPhoneNumberConfirmedAsync(user) is false)
            return;

        var cacheKey = $"AccountAlreadyExists_{user.Id}_{(isEmail ? "Email" : "Sms")}";

        if ((await cache.TryGetAsync<bool>(cacheKey, token: cancellationToken)).HasValue)
            return;

        await cache.SetAsync(cacheKey, true, options => options.SetDuration(TimeSpan.FromHours(1)), token: cancellationToken);

        if (isEmail)
        {
            var webAppUrl = HttpContext.Request.GetWebAppUrl();
            var signInLink = new Uri(webAppUrl, $"{PageUrls.SignIn}?email={Uri.EscapeDataString(user.Email!)}&culture={CultureInfo.CurrentUICulture.Name}");
            var forgotPasswordLink = new Uri(webAppUrl, $"{PageUrls.ForgotPassword}?culture={CultureInfo.CurrentUICulture.Name}");

            await emailService.SendAccountAlreadyExists(user, signInLink, forgotPasswordLink, cancellationToken);
        }
        else
        {
            await phoneService.SendSms(Localizer[nameof(AppStrings.AccountAlreadyExistsShortText)].ToString(), user.PhoneNumber!);
        }
    }

    /// <summary>
    /// An unconfirmed account keeps the password it was created with, by sign-up or by the sign-in page, only while every
    /// later sign-up or sign-in brings that same password; anything else (another password, or a one-time code) removes
    /// it, and this never sets one. So a password someone else typed for the address doesn't survive its owner signing
    /// up, signing in or asking for a code before confirming.
    /// Removed through the store, so the security stamp and the confirmation code already sent stay valid.
    /// </summary>
    private async Task SetUnconfirmedAccountPassword(User user, string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(password) is false)
        {
            await ValidatePassword(user, password);
        }

        if (user.PasswordHash is null
            || (string.IsNullOrEmpty(password) is false && userManager.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password) is not PasswordVerificationResult.Failed))
            return;

        await ((IUserPasswordStore<User>)userStore).SetPasswordHashAsync(user, null, cancellationToken);

        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);
    }

    private async Task ValidatePassword(User user, string password)
    {
        foreach (var passwordValidator in userManager.PasswordValidators)
        {
            var validationResult = await passwordValidator.ValidateAsync(userManager, user, password);

            if (validationResult.Succeeded is false)
                throw new ResourceValidationException(validationResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);
        }
    }
}
