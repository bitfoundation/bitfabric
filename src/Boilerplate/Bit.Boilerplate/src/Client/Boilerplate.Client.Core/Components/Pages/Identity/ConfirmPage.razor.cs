namespace Boilerplate.Client.Core.Components.Pages.Identity;

public partial class ConfirmPage
{
    private bool isWaiting;
    private bool isEmailConfirmed;
    private bool isPhoneConfirmed;
    private bool showEmailConfirmation;
    private bool showPhoneConfirmation;
    private int phoneCodeSentCount;
    private string? phoneCodeSentTo;
    private readonly ConfirmEmailRequestDto emailModel = new();
    private readonly ConfirmPhoneRequestDto phoneModel = new();
    private AppDataAnnotationsValidator emailValidatorRef = default!;
    private AppDataAnnotationsValidator phoneValidatorRef = default!;

    [AutoInject] private ITelemetryContext telemetryContext = default!;
    [AutoInject] private IIdentityController identityController = default!;

    [Parameter, SupplyParameterFromQuery(Name = "return-url")]
    public string? ReturnUrlQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "email")]
    public string? EmailQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "emailToken")]
    public string? EmailTokenQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "phoneNumber")]
    public string? PhoneNumberQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "phoneToken")]
    public string? PhoneTokenQueryString { get; set; }

    private string GetSafeReturnUrl() => Uri.IsAppRelativeUrl(ReturnUrlQueryString, requireLeadingSlash: false) ? ReturnUrlQueryString : PageUrls.Home;

    // The address typed here goes along, so the sign-in page opens on its tab with it filled in.
    private string SignInUrl => NavigationManager.GetUriWithQueryParameters(PageUrls.SignIn, new Dictionary<string, object?>
    {
        ["return-url"] = ReturnUrlQueryString ?? PageUrls.Home,
        ["email"] = string.IsNullOrWhiteSpace(emailModel.Email) ? null : emailModel.Email,
        ["phoneNumber"] = string.IsNullOrWhiteSpace(phoneModel.PhoneNumber) ? null : phoneModel.PhoneNumber
    });


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (string.IsNullOrWhiteSpace(EmailQueryString) is false)
        {
            emailModel.Email = EmailQueryString;
            showEmailConfirmation = true;

            if (string.IsNullOrWhiteSpace(EmailTokenQueryString) is false)
            {
                emailModel.Token = EmailTokenQueryString;
                isWaiting = InPrerenderSession; // The page is drawn busy until the app runs and confirms.
                await ConfirmEmail();
            }
        }

        if (string.IsNullOrWhiteSpace(PhoneNumberQueryString) is false)
        {
            phoneModel.PhoneNumber = PhoneNumberQueryString;
            showPhoneConfirmation = true;

            // The page that sent the user here just texted the code.
            if (string.IsNullOrWhiteSpace(PhoneTokenQueryString))
            {
                phoneCodeSentTo = PhoneNumberQueryString;
            }

            if (string.IsNullOrWhiteSpace(PhoneTokenQueryString) is false)
            {
                phoneModel.Token = PhoneTokenQueryString;
                isWaiting = InPrerenderSession;
                await ConfirmPhone();
            }
        }

        if (string.IsNullOrWhiteSpace(EmailQueryString) && string.IsNullOrWhiteSpace(PhoneNumberQueryString))
        {
            showEmailConfirmation = showPhoneConfirmation = true;
        }
    }

    private async Task ConfirmEmail()
    {
        if (isWaiting || string.IsNullOrWhiteSpace(emailModel.Email) || string.IsNullOrWhiteSpace(emailModel.Token)) return;

        await WrapRequest(async () =>
        {
            var signInResponse = await identityController.ConfirmEmail(new()
            {
                Email = emailModel.Email,
                Token = emailModel.Token
            }, CurrentCancellationToken);

            await AuthManager.CompleteSignIn(signInResponse, await AuthManager.GetRememberMe());

            NavigationManager.NavigateTo(GetSafeReturnUrl(), replace: true);

            isEmailConfirmed = true;
        }, () => emailValidatorRef);
    }

    private async Task ResendEmailToken()
    {
        if (isWaiting || emailValidatorRef.Require(nameof(ConfirmEmailRequestDto.Email), emailModel.Email, AppStrings.Email) is false) return;

        await WrapRequest(async () =>
        {
            await identityController.SendConfirmEmailToken(new() { Email = emailModel.Email, ReturnUrl = GetSafeReturnUrl() }, CurrentCancellationToken);

            emailValidatorRef.EmptyCode(nameof(ConfirmEmailRequestDto.Token));
            SnackBarService.Success(Localizer[nameof(AppStrings.SuccessfulSendTokenMessage)]);
        });
    }

    private async Task ConfirmPhone()
    {
        if (isWaiting || string.IsNullOrWhiteSpace(phoneModel.PhoneNumber) || string.IsNullOrWhiteSpace(phoneModel.Token)) return;

        await WrapRequest(async () =>
        {
            var signInResponse = await identityController.ConfirmPhone(new()
            {
                Token = phoneModel.Token,
                PhoneNumber = phoneModel.PhoneNumber
            }, CurrentCancellationToken);

            await AuthManager.CompleteSignIn(signInResponse, await AuthManager.GetRememberMe());

            NavigationManager.NavigateTo(GetSafeReturnUrl(), replace: true);

            isPhoneConfirmed = true;
        }, () => phoneValidatorRef);
    }

    private async Task ResendPhoneToken()
    {
        if (isWaiting || phoneValidatorRef.Require(nameof(ConfirmPhoneRequestDto.PhoneNumber), phoneModel.PhoneNumber, AppStrings.PhoneNumber) is false) return;

        await WrapRequest(async () =>
        {
            await identityController.SendConfirmPhoneToken(new() { PhoneNumber = phoneModel.PhoneNumber }, CurrentCancellationToken);

            phoneCodeSentTo = phoneModel.PhoneNumber;
            phoneCodeSentCount++;

            phoneValidatorRef.EmptyCode(nameof(ConfirmPhoneRequestDto.Token));
            SnackBarService.Success(Localizer[nameof(AppStrings.SuccessfulSendTokenMessage)]);
        });
    }

    /// <param name="codeForm">The form whose code the action sends, once it has rendered: a link's code goes out before it.</param>
    private async Task WrapRequest(Func<Task> action, Func<AppDataAnnotationsValidator?>? codeForm = null)
    {
        isWaiting = true;

        try
        {
            await action();
        }
        catch (KnownException e)
        {
            if (codeForm?.Invoke()?.DisplayRefusedCode(nameof(ConfirmEmailRequestDto.Token), e) is true) return;

            SnackBarService.Error(e.Message);
        }
        finally
        {
            isWaiting = false;
        }
    }
}
