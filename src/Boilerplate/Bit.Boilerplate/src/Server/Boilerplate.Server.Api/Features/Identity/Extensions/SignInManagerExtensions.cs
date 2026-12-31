//+:cnd:noEmit
using System.Reflection;
using Boilerplate.Server.Api;

namespace Microsoft.AspNetCore.Identity;

public static partial class SignInManagerExtensions
{
    /// <summary>
    /// What nobody types carries a token of one of these: the mailed link, a phone just confirmed, a provider or a passkey.
    /// A provider's also names the account's own email and phone number it vouched for.
    /// </summary>
    private static readonly string[] tokenMethods = ["Email", "Sms", "External", "External+Email", "External+Sms", "External+Email+Sms", "WebAuthn"];

    extension(SignInManager<User> signInManager)
    {
        /// <summary>Six digits for somebody to type, or a long token for what nobody types, which an account's lock leaves alone.</summary>
        public Task<string> GenerateOtp(User user, string authenticationMethod, bool isTyped)
        {
            return signInManager.UserManager.GenerateUserTokenAsync(user, GetOtpProvider(isTyped), GetOtpPurpose(user, authenticationMethod));
        }

        /// <summary>The ways the account gets a code to type, which are the ones a typed code is compared with.</summary>
        private async Task<string[]> GetTypedOtpMethods(User user)
        {
            List<string> methods = [];

            if (await signInManager.UserManager.IsEmailConfirmedAsync(user)) methods.Add("Email");
            if (await signInManager.UserManager.IsPhoneNumberConfirmedAsync(user)) methods.Add("Sms");
            //#if (notification == true || signalR == true)
            // Native push notification, web push or SignalR message.
            var requestAborted = signInManager.Context.RequestAborted;
            var dbContext = signInManager.Context.RequestServices.GetRequiredService<AppDbContext>();
            if (await dbContext.UserSessions.AnyAsync(us => us.UserId == user.Id && us.Trusted, requestAborted)) methods.Add("Push");
            //#endif

            return [.. methods];
        }

        /// <summary>
        /// The app invokes <see cref="OtpSignIn"/> in the following scenarios:
        ///
        /// 1. When the user opts to sign in using a 6-digit code received via SMS.
        /// 2. When the user chooses to sign in using a 6-digit code sent via email, or opens the magic link beside it, which carries a long token instead.
        /// 3. After a successful email confirmation after sign-up, to automatically sign in the confirmed user for an improved user experience.
        /// 4. After a successful phone number confirmation after sign-up, to automatically sign in the confirmed user for a smoother user experience.
        /// 5. When the browser is redirected to a magic link created after a external sign-in, to automatically authenticate the user.
        /// 6. When the user opts to sign in using a 6-digit code delivered via native push notification, web push or SignalR message (if configured).
        /// 7. When the system opts to sign in the user using a token generated after a successful WebAuthn process.
        ///
        /// It's important to clarify the authentication method (e.g., External, Email, SMS, Push, or WebAuth)
        /// to avoid sending a second step to the same communication channel: For successful two-step authentication, the user must use a different method for the second step.
        /// </summary>

        public async Task<(SignInResult signInResult, string? authenticationMethod, string? usedChannels)> OtpSignIn(User user, string otp)
        {
            var appSettings = signInManager.Context.RequestServices.GetRequiredService<ServerApiSettings>();
            var timeProvider = signInManager.Context.RequestServices.GetRequiredService<TimeProvider>();

            var expired = user.OtpRequestedOn is null || (timeProvider.GetUtcNow() - user.OtpRequestedOn.Value) > appSettings.Identity.OtpTokenLifetime;

            var userManager = signInManager.UserManager;
            var isTyped = otp.Length is 6;
            var lockedOut = await userManager.IsLockedOutAsync(user);

            if (lockedOut && isTyped) return (SignInResult.LockedOut, null, null);

            if (expired)
                throw new BadRequestException(nameof(AppStrings.ExpiredToken));

            if (await signInManager.CanSignInAsync(user) is false) return (SignInResult.NotAllowed, null, null);

            bool tokenIsValid = false;
            string? usedChannels = null;

            foreach (var authMethod in isTyped ? await signInManager.GetTypedOtpMethods(user) : tokenMethods)
            {
                tokenIsValid = await userManager.VerifyUserTokenAsync(user!, GetOtpProvider(isTyped), GetOtpPurpose(user, authMethod), otp!);
                if (tokenIsValid)
                {
                    usedChannels = authMethod;
                    break;
                }
            }

            if (tokenIsValid is false)
            {
                if (lockedOut) return (SignInResult.LockedOut, null, null);

                await userManager.AccessFailedAsync(user);
                return (await userManager.IsLockedOutAsync(user) ? SignInResult.LockedOut : SignInResult.Failed, null, null);
            }

            var authenticationMethod = usedChannels!.Split('+')[0];
            signInManager.Context.Items[AppClaimTypes.METHOD] = authenticationMethod;

            return (await SignInOrTwoFactorAsync(signInManager, user), authenticationMethod, usedChannels); // See SignInManager.SignInOrTwoFactorAsync in aspnetcore repo
        }
    }

    private static string GetOtpProvider(bool isTyped) => isTyped ? TokenOptions.DefaultPhoneProvider : TokenOptions.DefaultProvider;

    private static string GetOtpPurpose(User user, string authenticationMethod) => FormattableString.Invariant($"Otp_{authenticationMethod},{user.OtpRequestedOn?.ToUniversalTime()}");

    private static async Task<SignInResult> SignInOrTwoFactorAsync(SignInManager<User> signInManager, User user)
    {
        if (user.TwoFactorEnabled)
        {
            // Allow the two-factor flow to continue later within the same request
            var twoFactorAuthenticationInfo = Activator.CreateInstance(_TwoFactorAuthenticationInfoType);
            _TwoFactorAuthenticationInfoTypeUserProperty.SetValue(twoFactorAuthenticationInfo, user);
            _TwoFactorInfoField.SetValue(signInManager, twoFactorAuthenticationInfo);

            return SignInResult.TwoFactorRequired;
        }

        await signInManager.UserManager.ResetAccessFailedCountAsync(user);
        user.OtpRequestedOn = null; // invalidates the OTP. For those with 2fa, the OTP is invalidated when the user signs in successfully in TwoFactorSignIn method.
        var updateResult = await signInManager.UserManager.UpdateAsync(user);
        if (updateResult.Succeeded is false)
            throw new ResourceValidationException(updateResult.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);

        await signInManager.SignInAsync(user!, isPersistent: false);

        return SignInResult.Success;
    }

    private static readonly Type _TwoFactorAuthenticationInfoType = typeof(SignInManager<User>)
        .GetTypeInfo()
        .DeclaredNestedTypes.Single(t => t.Name is "TwoFactorAuthenticationInfo")
        .MakeGenericType(typeof(User));

    private static readonly PropertyInfo _TwoFactorAuthenticationInfoTypeUserProperty = _TwoFactorAuthenticationInfoType!
        .GetProperty("User")!;

    private static readonly FieldInfo _TwoFactorInfoField = typeof(SignInManager<User>)
        .GetField("_twoFactorInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;
}
