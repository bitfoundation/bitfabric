//+:cnd:noEmit

namespace Boilerplate.Client.Core.Components.Pages.Identity.SignUp;

public partial class SignUpPage
{
    [Parameter, SupplyParameterFromQuery(Name = "return-url")]
    public string? ReturnUrlQueryString { get; set; }

    // Loaded once for the providers' row and the one-tap button: the api client carries the pre-rendered answer over, which only one call can take.
    private string[]? externalProviders;

    private bool isWaiting;
    private Action? pubSubUnsubscribe;
    private AppDataAnnotationsValidator? validatorRef;

    private const string EmailTabKey = nameof(SignUpRequestDto.Email);
    private const string PhoneNumberTabKey = nameof(SignUpRequestDto.PhoneNumber);
    private readonly SignUpRequestDto signUpModel = new() { UserName = Guid.CreateVersion7().ToString() };

    // The address typed here goes along, so the sign-in page opens on its tab with it filled in.
    private string SignInUrl => NavigationManager.GetUriWithQueryParameters(PageUrls.SignIn, new Dictionary<string, object?>
    {
        ["return-url"] = ReturnUrlQueryString ?? PageUrls.Home,
        ["email"] = string.IsNullOrWhiteSpace(signUpModel.Email) ? null : signUpModel.Email,
        ["phoneNumber"] = string.IsNullOrWhiteSpace(signUpModel.PhoneNumber) ? null : signUpModel.PhoneNumber
    });

    /// <summary>
    /// Both tabs bind to the same model, so a value typed on one and then left behind would still be submitted - from
    /// a text box the user can no longer see. An account is meant to be registered with a single identifier and grow
    /// the second one later from Settings, so only the tab in view is kept.
    /// </summary>
    private void CleanModel(BitPivotItem tab)
    {
        if (tab.Key is PhoneNumberTabKey)
        {
            signUpModel.Email = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignUpRequestDto.Email)));
        }
        else
        {
            signUpModel.PhoneNumber = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignUpRequestDto.PhoneNumber)));
        }
    }

    [AutoInject] private ILocalHttpServer localHttpServer = default!;
    [AutoInject] private IIdentityController identityController = default!;
    [AutoInject] private IExternalNavigationService externalNavigationService = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (FeatureSwitches.SignUp is false) return;

        try
        {
            externalProviders = await identityController.GetSupportedExternalAuthSchemes(CurrentCancellationToken);
        }
        catch
        {
            // The providers' row stops waiting for them; the error still reaches the app's handler.
            externalProviders = [];
            throw;
        }
    }

    private async Task DoSignUp()
    {
        if (isWaiting) return;

        //#if (captcha == "reCaptcha")
        var googleRecaptchaResponse = await JSRuntime.GoogleRecaptchaGetResponse();
        if (string.IsNullOrWhiteSpace(googleRecaptchaResponse))
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.InvalidGoogleRecaptchaChallenge)]);
            return;
        }

        signUpModel.GoogleRecaptchaResponse = googleRecaptchaResponse;
        //#endif
        signUpModel.ReturnUrl = ReturnUrlQueryString ?? PageUrls.Home;

        isWaiting = true;

        try
        {
            await identityController.SignUp(signUpModel, CurrentCancellationToken);

            NavigateToConfirmPage();
        }
        catch (BadRequestException e) when (e.Key == nameof(AppStrings.UserIsNotConfirmed))
        {
            NavigateToConfirmPage();
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);

            //#if (captcha == "reCaptcha")
            await JSRuntime.GoogleRecaptchaReset();
            //#endif
        }
        finally
        {
            isWaiting = false;
        }
    }

    private void NavigateToConfirmPage()
    {
        var queryParams = new Dictionary<string, object?>
        {
            { "return-url", ReturnUrlQueryString }
        };
        if (string.IsNullOrWhiteSpace(signUpModel.Email) is false)
        {
            queryParams.Add("email", signUpModel.Email);
        }
        if (string.IsNullOrWhiteSpace(signUpModel.PhoneNumber) is false)
        {
            queryParams.Add("phoneNumber", signUpModel.PhoneNumber);
        }
        var confirmUrl = NavigationManager.GetUriWithQueryParameters(PageUrls.Confirm, queryParams);
        NavigationManager.NavigateTo(confirmUrl, replace: true);
    }

    private async Task ExternalSignUp(string provider)
    {
        try
        {
            pubSubUnsubscribe?.Invoke();
            pubSubUnsubscribe = PubSubService.Subscribe(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, async (uriString) =>
            {
                // External sign-in creates a new user automatically, so we only need to navigate to the sign-in page to automatically sign-in the user by provided OTP.
                var url = uriString?.ToString();
                if (Uri.IsAppRelativeUrl(url) is false) return;

                // Shown here, since the sign-in page only gives an error in its url the generic message.
                var queryIndex = url.IndexOf('?');
                if (queryIndex >= 0 && AppQueryStringCollection.Parse(url[queryIndex..]).TryGetValue("error", out var error) && error?.ToString() is { Length: > 0 } errorKey)
                {
                    var message = Localizer[errorKey];
                    await InvokeAsync(() => SnackBarService.Error(message.ResourceNotFound ? Localizer[nameof(AppStrings.ExternalSignInUnknownError)] : message));
                    return;
                }

                NavigationManager.NavigateTo(url, replace: true);
            });

            var port = localHttpServer.EnsureStarted();

            var redirectUrl = await identityController.GetExternalSignInUri(provider, ReturnUrlQueryString, port is -1 ? null : port, localHttpServer.CreateExternalSignInNonce(), CurrentCancellationToken);

            await externalNavigationService.NavigateTo(redirectUrl);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        pubSubUnsubscribe?.Invoke();

        await base.DisposeAsync(disposing);
    }
}
