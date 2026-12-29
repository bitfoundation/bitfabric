//+:cnd:noEmit
using System.Text.Json;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Boilerplate.Workbench.Components.Pages.AppPages;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The stand-in for the app's <see cref="IIdentityController"/>, for what a signed-in page asks of it: confirming it's the
/// user with a code or a passkey (the refresh the app's ElevatedAccessModal makes), the passkey ceremony's options and its
/// check, and the WhatsApp and Telegram links under a texted code. A code is any six digits but <see cref="WorkbenchAccess.WrongCode"/>,
/// as no message carries one here; a passkey always passes, and both links show and send nothing.
/// The sign-in and sign-up pages go through each of their steps on it, sending nothing, until the one that would sign in,
/// which says the view signs in from the View tab instead.
/// </summary>
public sealed class WorkbenchIdentityController(WorkbenchScenarioState scenarioState,
                                                WorkbenchElevation elevation,
                                                WorkbenchAccess access,
                                                IAuthTokenProvider tokenProvider,
                                                //#if (multitenant == true)
                                                WorkbenchTenants tenants,
                                                //#endif
                                                IStringLocalizer<AppStrings> localizer,
                                                IStringLocalizer<WorkbenchStrings> workbenchLocalizer)
    : WorkbenchStandIn(scenarioState, "identity"), IIdentityController
{
    /// <summary>How the server answers a new password.</summary>
    public const string ResetSwitch = "reset";
    public const string ExpiredCode = "expired";
    public const string TwoStepOn = "two-step";

    public async Task<TokenResponseDto> Refresh(RefreshTokenRequestDto request, CancellationToken cancellationToken)
    {
        await ScenarioState.Save(cancellationToken);

        if (request.ElevatedAccessToken is { } code)
        {
            if (code.Length is not 6 || code.All(char.IsAsciiDigit) is false || code is WorkbenchAccess.WrongCode)
                throw new BadRequestException(localizer[nameof(AppStrings.InvalidToken)]);

            elevation.Confirm();
        }
        else if (request.WebAuthnClientResponse is not null)
        {
            elevation.Confirm();
        }
        //#if (multitenant == true)
        else if (request.RequestedTenantId is { } tenantId)
        {
            if (access.Case is not null)
            {
                access.EnterTenant(tenantId);
            }
            else
            {
                tenants.Enter(tenantId);
            }
        }
        //#endif
        else
        {
            access.Refresh();
        }

        return new()
        {
            TokenType = "Bearer",
            AccessToken = await tokenProvider.GetAccessToken(),
            RefreshToken = WorkbenchViewStorage.RefreshToken,
            ExpiresIn = (long)TimeSpan.FromHours(1).TotalSeconds
        };
    }

    /// <summary>Options the Workbench's passkey stand-in reads none of (See WorkbenchWebAuthnService).</summary>
    public Task<JsonElement> GetWebAuthnAssertionOptions(WebAuthnAssertionOptionsRequestDto request, CancellationToken cancellationToken)
        => Task.FromResult(JsonSerializer.SerializeToElement(new { challenge = "workbench" }));

    public Task<JsonElement> VerifyWebAuthAssertion(JsonElement clientResponse, CancellationToken cancellationToken)
        => Task.FromResult(clientResponse);

    public Task<PhoneCodeChannel[]> GetPhoneCodeChannels(string? phoneNumber = null, CancellationToken cancellationToken = default)
        => Task.FromResult<PhoneCodeChannel[]>([PhoneCodeChannel.WhatsApp, PhoneCodeChannel.Telegram]);

    public Task SendPhoneCode(SendPhoneCodeRequestDto request, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SendConfirmEmailToken(SendEmailTokenRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    public Task<TokenResponseDto> ConfirmEmail(ConfirmEmailRequestDto request, CancellationToken cancellationToken) => SignsInFromTheViewTab<TokenResponseDto>(cancellationToken);

    public Task<string> SignInWithIdToken(IdTokenSignInRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task SendConfirmPhoneToken(SendPhoneTokenRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    public Task<TokenResponseDto> ConfirmPhone(ConfirmPhoneRequestDto request, CancellationToken cancellationToken) => SignsInFromTheViewTab<TokenResponseDto>(cancellationToken);

    public Task SendResetPasswordToken(SendResetPasswordTokenRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    public Task ResetPassword(ResetPasswordRequestDto request, CancellationToken cancellationToken) => Save(() =>
    {
        switch (ScenarioState.Scenario.GetSwitch(ResetSwitch))
        {
            case ExpiredCode:
                throw new BadRequestException(localizer[nameof(AppStrings.ExpiredToken)]);
            case TwoStepOn when string.IsNullOrEmpty(request.TwoFactorCode):
                throw new BadRequestException(localizer[nameof(AppStrings.ResetPasswordTwoFactorCodeRequired)]);
        }
    }, cancellationToken);

    public Task RevokeRefreshToken(RefreshTokenRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task SignUp(SignUpRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    /// <summary>A password leads on to the two-step code, as for an account that has it on, so that step can be seen too, or to the answer the page's switch picks.</summary>
    public async Task<SignInResponseDto> SignIn(SignInRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.TwoFactorCode) is false)
            return await SignsInFromTheViewTab<SignInResponseDto>(cancellationToken);

        return await Save(() =>
        {
            if (request.Otp is SignInHost.StepCode)
                throw new BadRequestException(localizer[nameof(AppStrings.UserIsNotConfirmed)]);

            RefuseAsPicked();
            return new SignInResponseDto { RequiresTwoFactor = true };
        }, cancellationToken);
    }

    public Task SendTwoFactorToken(SignInRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    public Task SendOtp(IdentityRequestDto request, string? returnUrl = null, CancellationToken cancellationToken = default) => Save(() =>
    {
        // The server's answer to a code asked for has no password in it.
        if (SignInHost.Pick(ScenarioState.Scenario, SignInHost.AnswerSwitch) is SignInHost.NotConfirmed)
        {
            RefuseAsPicked();
        }
    }, cancellationToken);

    /// <summary>The server's refusal the sign-in page's switch picks, or none.</summary>
    private void RefuseAsPicked()
    {
        switch (SignInHost.Pick(ScenarioState.Scenario, SignInHost.AnswerSwitch))
        {
            case SignInHost.WrongPassword:
                throw new UnauthorizedException(localizer[nameof(AppStrings.InvalidUserCredentials)]);
            case SignInHost.LockedOut:
                // The server spells the wait out, with a package the client has no use for.
                throw new BadRequestException(localizer[nameof(AppStrings.UserLockedOut), "5:00"]);
            case SignInHost.NotConfirmed:
                throw new BadRequestException(localizer[nameof(AppStrings.UserIsNotConfirmed)]);
        }
    }

    public Task<string> GetExternalSignInUri(string provider, string? returnUrl = null, int? localHttpPort = null, string? localHttpNonce = null, CancellationToken cancellationToken = default)
        => SignsInFromTheViewTab<string>(cancellationToken);

    public Task<SignInResponseDto> VerifyWebAuthAndSignIn(VerifyWebAuthnAndSignInRequestDto request, CancellationToken cancellationToken) => SignsInFromTheViewTab<SignInResponseDto>(cancellationToken);

    public Task VerifyWebAuthAndSendTwoFactorToken(JsonElement clientResponse, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<string[]> GetSupportedExternalAuthSchemes(CancellationToken cancellationToken) => Load("external-schemes", () => SignInHost.Providers(ScenarioState.Scenario), () => [], cancellationToken);

    private async Task<T> SignsInFromTheViewTab<T>(CancellationToken cancellationToken)
    {
        await ScenarioState.Save(cancellationToken);

        throw new BadRequestException(workbenchLocalizer[nameof(WorkbenchStrings.SignInNote)]);
    }
}
