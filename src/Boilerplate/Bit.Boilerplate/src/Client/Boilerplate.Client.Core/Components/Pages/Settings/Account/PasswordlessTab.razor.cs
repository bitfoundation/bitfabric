namespace Boilerplate.Client.Core.Components.Pages.Settings.Account;

public partial class PasswordlessTab
{
    private bool isConfigured;
    private bool isAvailable = false;


    [AutoInject] IUserController userController = default!;
    [AutoInject] IWebAuthnService webAuthnService = default!;
    [AutoInject] IIdentityController identityController = default!;


    [Parameter] public UserDto? User { get; set; }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (User?.UserName is null) return;

        isAvailable = await webAuthnService.IsWebAuthnAvailable();
        isConfigured = await webAuthnService.IsWebAuthnConfigured(User.Id);
    }


    private async Task EnablePasswordless()
    {
        if (User?.UserName is null) return;

        // Elevate BEFORE the ceremony, not after: GetWebAuthnCredentialOptions writes a 3 minute cache entry and
        // TryEnterElevatedAccessMode rotates the access token, so doing it first means the fresh token is what
        // CreateWebAuthnCredential travels on and the user is never asked for a code once the passkey already exists.
        // Short-circuits to true when the session is already elevated, so a two factor sign-in adds no prompt.
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var options = await userController.GetWebAuthnCredentialOptions(CurrentCancellationToken);

        JsonElement attestationResponse;
        try
        {
            attestationResponse = (await webAuthnService.CreateWebAuthnCredential(options));
        }
        catch (Exception ex)
        {
            // we can safely handle the exception thrown here since it mostly because of a timeout or user cancelling the native ui.
            ExceptionHandler.Handle(ex, AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
            return;
        }

        await userController.CreateWebAuthnCredential(attestationResponse, CurrentCancellationToken);

        await webAuthnService.SetWebAuthnConfiguredUserId(User.Id);

        isConfigured = true;

        SnackBarService.Success(Localizer[nameof(AppStrings.EnablePasswordlessSuccessMessage)]);
    }

    private async Task DisablePasswordless()
    {
        if (User?.UserName is null) return;

        var options = await identityController.GetWebAuthnAssertionOptions(new() { UserIds = [User.Id] }, CurrentCancellationToken);

        JsonElement assertion;
        try
        {
            assertion = (await webAuthnService.GetWebAuthnCredential(options));
        }
        catch (Exception ex)
        {
            // we can safely ignore the exception thrown here since it mostly because of a timeout or user cancelling the native ui.
            // In case passkey is no longer valid, the browser would show a message dialog itself.
            ExceptionHandler.Handle(ex, ExceptionDisplayKind.None);
            return;
        }
        finally
        {
            // Regardless of whether the user actively cancelled the operation, it has timed out or the passkey is no longer valid,
            // the browser throws the same generic error.
            // As a result, we cannot reliably distinguish the root cause of the failure.
            // To allow the user to attempt configuration again, we must clear the stored user ID here.
            await webAuthnService.RemoveWebAuthnConfiguredUserId(User.Id);
            isConfigured = false;
        }

        await identityController.VerifyWebAuthAssertion(assertion, CurrentCancellationToken);

        await userController.DeleteWebAuthnCredential(assertion, CurrentCancellationToken);

        SnackBarService.Success(Localizer[nameof(AppStrings.DisablePasswordlessSuccessMessage)]);
    }
}
