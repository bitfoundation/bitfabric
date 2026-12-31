namespace Boilerplate.Client.Core.Components.Pages.Settings.Account;

public partial class ChangeEmailTab
{
    [Parameter] public string? Email { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "email")]
    public string? EmailQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "emailToken")]
    public string? EmailTokenQueryString { get; set; }

    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [CascadingParameter] public UserDto? CurrentUser { get; set; }


    [AutoInject] private IUserController userController = default!;


    private bool isWaiting;
    /// <summary>
    /// Moves on with every send and every Go back, so a send that finds it moved on when it comes back knows the user
    /// went back meanwhile, and leaves the step they chose as it is.
    /// </summary>
    private int sendAttempt;
    private bool showConfirmation;
    private bool isEmailUnavailable = true;
    private readonly ChangeEmailRequestDto changeModel = new();
    private readonly SendEmailTokenRequestDto sendModel = new();
    private AppDataAnnotationsValidator? changeValidatorRef;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (string.IsNullOrWhiteSpace(EmailQueryString) is false)
        {
            showConfirmation = true;
            isEmailUnavailable = false;
            changeModel.Email = EmailQueryString;
            sendModel.Email = EmailQueryString;

            if (string.IsNullOrWhiteSpace(EmailTokenQueryString) is false)
            {
                changeModel.Token = EmailTokenQueryString;

                if (InPrerenderSession is false)
                {
                    await ChangeEmail();
                }
            }
        }
    }


    private async Task SendToken()
    {
        if (isWaiting) return;

        if (sendModel.Email == Email)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.SameEmailErrorMessage)]);
            return;
        }

        var attempt = ++sendAttempt;

        // Proving the NEW address (the code sent below) is only half of it - the server also requires the user to prove
        // she still holds the CURRENT one, by quoting a code sent to it. That is what elevated access is.
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false || attempt != sendAttempt) return;

        isWaiting = true;

        try
        {
            await userController.SendChangeEmailToken(sendModel, CurrentCancellationToken);

            if (attempt != sendAttempt) return;

            showConfirmation = true;
            isEmailUnavailable = false;
            changeModel.Email = sendModel.Email;
            changeValidatorRef?.EmptyCode(nameof(ChangeEmailRequestDto.Token));

            SnackBarService.Success(Localizer[nameof(AppStrings.SuccessfulSendTokenMessage)]);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            isWaiting = false;
        }
    }

    private async Task ChangeEmail()
    {
        if (isWaiting) return;

        isWaiting = true;

        try
        {
            await userController.ChangeEmail(changeModel, CurrentCancellationToken);

            if (CurrentUser is not null)
            {
                CurrentUser.Email = changeModel.Email;
                PubSubService.Publish(ClientAppMessages.PROFILE_UPDATED, CurrentUser);
            }

            SnackBarService.Warning(Localizer[nameof(AppStrings.SignOutOfAllDevicesWarningMessage)]);

            showConfirmation = false;
            isEmailUnavailable = true;
            sendModel.Email = changeModel.Email = changeModel.Token = null;
        }
        catch (KnownException e)
        {
            if (changeValidatorRef?.DisplayRefusedCode(nameof(ChangeEmailRequestDto.Token), e) is true) return;

            SnackBarService.Error(e.Message);
        }
        finally
        {
            isWaiting = false;
        }
    }

    private async Task GoBack()
    {
        sendAttempt++;

        sendModel.Email = null;
        changeModel.Email = null;

        showConfirmation = false;
        isEmailUnavailable = true;
    }
}
