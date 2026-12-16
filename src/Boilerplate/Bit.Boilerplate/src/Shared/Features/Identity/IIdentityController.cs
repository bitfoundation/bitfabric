//+:cnd:noEmit

namespace Boilerplate.Shared.Features.Identity;

[Route("api/v1/[controller]/[action]/")]
public interface IIdentityController : IAppController
{
    [HttpPost]
    Task SendConfirmEmailToken(SendEmailTokenRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    Task<TokenResponseDto> ConfirmEmail(ConfirmEmailRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task SendConfirmPhoneToken(SendPhoneTokenRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    Task<TokenResponseDto> ConfirmPhone(ConfirmPhoneRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task SendResetPasswordToken(SendResetPasswordTokenRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    Task ResetPassword(ResetPasswordRequestDto request, CancellationToken cancellationToken);

    public const string RefreshUri = "api/v1/Identity/Refresh";
    [HttpPost]
    Task<TokenResponseDto> Refresh(RefreshTokenRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task RevokeRefreshToken(RefreshTokenRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    //#if (captcha == "reCaptcha")
    [NoRetryPolicy] // Please note that retrying requests with Google reCaptcha will not work, as the Google verification mechanism only accepts a captcha response once.
    //#endif
    Task SignUp(SignUpRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    Task<SignInResponseDto> SignIn(SignInRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task SendTwoFactorToken(SignInRequestDto request, CancellationToken cancellationToken);

    [HttpPost("{?returnUrl}")]
    Task SendOtp(IdentityRequestDto request, string? returnUrl = null, CancellationToken cancellationToken = default);

    [HttpGet("{?provider,returnUrl,localHttpPort,localHttpNonce}")]
    Task<string> GetExternalSignInUri(string provider, string? returnUrl = null, int? localHttpPort = null, string? localHttpNonce = null, CancellationToken cancellationToken = default);

    [HttpPost]
    Task<JsonElement> GetWebAuthnAssertionOptions(WebAuthnAssertionOptionsRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task<JsonElement> VerifyWebAuthAssertion(JsonElement clientResponse, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task<SignInResponseDto> VerifyWebAuthAndSignIn(VerifyWebAuthnAndSignInRequestDto request, CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task VerifyWebAuthAndSendTwoFactorToken(JsonElement clientResponse, CancellationToken cancellationToken) => default!;

    /// <summary>
    /// Signs in with the ID token of a device's own sign-in, Google's or Apple's, and answers with the sign-in page's address
    /// and its one-time code, as an outside provider's sign-in ends.
    /// </summary>
    [HttpPost]
    Task<string> SignInWithIdToken(IdTokenSignInRequestDto request, CancellationToken cancellationToken);

    [HttpGet]
    Task<string[]> GetSupportedExternalAuthSchemes(CancellationToken cancellationToken);

    /// <summary>
    /// The channels a code texted to this number can go over too: the ones whose settings are filled in and that deliver to
    /// the number's country. A signed-in user leaves the number out for their own.
    /// </summary>
    [HttpGet("{?phoneNumber}")]
    Task<PhoneCodeChannel[]> GetPhoneCodeChannels(string? phoneNumber = null, CancellationToken cancellationToken = default);

    [HttpPost]
    Task SendPhoneCode(SendPhoneCodeRequestDto request, CancellationToken cancellationToken);
}
