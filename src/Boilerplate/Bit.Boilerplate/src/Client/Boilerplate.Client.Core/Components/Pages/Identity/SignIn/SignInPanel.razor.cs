//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

public partial class SignInPanel
{
    private bool isWaiting;
    private bool isOtpSent;
    private int otpSentCount;
    private int tfaCodeSentCount;
    private string? tfaCodeSentToPhoneNumber;
    private bool isNewUser; // Assume the user is existing unless they provide an email or phone number that doesn't exists in database.
    private bool showWebAuthn;
    private bool successfulSignIn;
    private bool requiresTwoFactor;
    private SignInPanelTab currentTab;
    private Action? pubSubUnsubscribe;
    private JsonElement? webAuthnAssertion;
    private SignInPanelType internalSignInPanelType;
    private readonly SignInRequestDto model = new();
    private AppDataAnnotationsValidator? validatorRef;
    private BitTextField? emailField;
    private BitPhoneInput? phoneField;
    private bool HasIdentifier => string.IsNullOrWhiteSpace(model.Email) is false || string.IsNullOrWhiteSpace(model.PhoneNumber) is false;
    private string GetSafeReturnUrl()
    {
        var returnUrl = ReturnUrl ?? ReturnUrlQueryString;

        return Uri.IsAppRelativeUrl(returnUrl, requireLeadingSlash: false) ? returnUrl : PageUrls.Home;
    }

    // The address typed here goes along, so the forgot password page opens on its tab with it filled in.
    private string ForgotPasswordUrl => NavigationManager.GetUriWithQueryParameters(PageUrls.ForgotPassword, new Dictionary<string, object?>
    {
        ["return-url"] = GetSafeReturnUrl(),
        ["email"] = currentTab is SignInPanelTab.Email && string.IsNullOrWhiteSpace(model.Email) is false ? model.Email : null,
        ["phoneNumber"] = currentTab is SignInPanelTab.Phone && string.IsNullOrWhiteSpace(model.PhoneNumber) is false ? model.PhoneNumber : null
    });

    [Parameter]
    public string? ReturnUrl { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "return-url")]
    public string? ReturnUrlQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "email")]
    public string? EmailQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "phoneNumber")]
    public string? PhoneNumberQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "otp")]
    public string? OtpQueryString { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "error")]
    public string? ErrorQueryString { get; set; }

    [Parameter] public Action? OnSuccess { get; set; } // The SignInModalService will show this page as a modal dialog, and this action will be invoked when the sign-in is successful.
    [Parameter] public SignInPanelType SignInPanelType { get; set; } // Check out SignInModalService for more details

    /// <summary>
    /// The outside providers the server offers, for the providers' row and the one-tap button. Kept from the pre-render,
    /// so the page doesn't load them again, and move its form, as it becomes interactive.
    /// </summary>
    [PersistentState] public string[]? ExternalProviders { get; set; }

    [AutoInject] private IWebAuthnService webAuthnService = default!;
    [AutoInject] private ILocalHttpServer localHttpServer = default!;
    [AutoInject] private ITelemetryContext telemetryContext = default!;
    [AutoInject] private IIdentityController identityController = default!;
    [AutoInject] private IExternalNavigationService externalNavigationService = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        internalSignInPanelType = SignInPanelType;

        model.Email = EmailQueryString;
        model.PhoneNumber = PhoneNumberQueryString;

        if (string.IsNullOrWhiteSpace(OtpQueryString) is false)
        {
            model.Otp = OtpQueryString;

            if (InPrerenderSession is false &&
                (string.IsNullOrWhiteSpace(model.Email) is false ||
                 string.IsNullOrWhiteSpace(model.PhoneNumber) is false))
            {
                // CleanModel keeps only the identifier of the tab picked, so the tab follows the one this code came with.
                currentTab = string.IsNullOrWhiteSpace(model.Email) ? SignInPanelTab.Phone : SignInPanelTab.Email;

                await DoSignIn();

                // The one-time code is spent, whether or not it worked. It has no input of its own while the
                // panel is in its password/magic-link layout, so anything left here would be invisible to the
                // user and would still make the next submit an OTP sign-in: the server picks the credential
                // type from this field alone (IdentityController.SignIn -> isOtpSignIn).
                if (requiresTwoFactor is false)
                {
                    model.Otp = null;
                }
            }
        }

        // Anyone's link can carry this, so it only gets the generic message; the real one comes through ExternalSignIn's callback.
        if (string.IsNullOrWhiteSpace(ErrorQueryString) is false)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.ExternalSignInUnknownError)]);
        }

        ExternalProviders ??= await identityController.GetSupportedExternalAuthSchemes(CurrentCancellationToken);
    }

    private async Task HideTfaAndOtpPanels(LocationChangingContext args)
    {
        // We're treating OtpPanel and TfaPanel as modal dialogs. This means that no matter where the user tries to navigate,
        // we will block the navigation and close either the TfaPanel or OtpPanel if it's visible.
        // The only exception to this is when the sign-in process is successful.
        if (successfulSignIn)
            return;

        args.PreventNavigation();

        webAuthnAssertion = null;

        isNewUser = false;

        isOtpSent = false;
        model.Otp = null;

        requiresTwoFactor = false;
        model.TwoFactorCode = null;
        tfaCodeSentToPhoneNumber = null;

        await InvokeAsync(StateHasChanged);
    }

    private async Task DoSignIn()
    {
        if (isOtpSent && string.IsNullOrWhiteSpace(model.Otp)) return;

        isWaiting = true;
        successfulSignIn = false;

        await InvokeAsync(StateHasChanged); // External sign-in callback will eventually call this method, so we need to update the UI immediately. See ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK references.

        try
        {
            if (requiresTwoFactor && string.IsNullOrWhiteSpace(model.TwoFactorCode)) return;

            if (webAuthnAssertion.HasValue)
            {
                var response = await identityController.VerifyWebAuthAndSignIn(new VerifyWebAuthnAndSignInRequestDto
                {
                    ClientResponse = webAuthnAssertion.Value,
                    TfaCode = model.TwoFactorCode
                }, CurrentCancellationToken);

                requiresTwoFactor = response.RequiresTwoFactor;

                if (requiresTwoFactor is false)
                {
                    successfulSignIn = true;
                    await AuthManager.CompleteSignIn(response!, model.RememberMe);
                }
            }
            else
            {
                CleanModel();

                //#if (framework == 'net11.0')
                if (validatorRef is not null && await validatorRef.EditContext.ValidateAsync(CurrentCancellationToken) is false) return;
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                if (validatorRef?.EditContext.Validate() is false) return;
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif

                if (isNewUser is false)
                {
                    model.ReturnUrl = GetSafeReturnUrl();

                    requiresTwoFactor = await AuthManager.SignIn(model, CurrentCancellationToken);

                }
                else
                {
                    // Check out SignInModalService for more details
                    var signInResponse = string.IsNullOrWhiteSpace(model.Email) is false
                        ? await identityController.ConfirmEmail(new() { Token = model.Otp, Email = model.Email }, CurrentCancellationToken)
                        : await identityController.ConfirmPhone(new() { Token = model.Otp, PhoneNumber = model.PhoneNumber }, CurrentCancellationToken);

                    await AuthManager.CompleteSignIn(signInResponse, model.RememberMe);
                }

                if (requiresTwoFactor is false)
                {
                    successfulSignIn = true;
                }
            }

            if (successfulSignIn)
            {
                if (OnSuccess is not null)
                {
                    OnSuccess.Invoke();
                }
                else
                {
                    NavigationManager.NavigateTo(GetSafeReturnUrl(), replace: true);
                }
            }
        }
        catch (BadRequestException e) when (e.Key == nameof(AppStrings.UserIsNotConfirmed))
        {
            ShowOtpForNewUsers();
        }
        catch (KnownException e)
        {
            // To disable the sign-in button until a specific time after a user lockout, use the value of `e.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn)`.
            webAuthnAssertion = null;
            SnackBarService.Error(e is ResourceValidationException re
                ? string.Join(" ", re.Payload.Details.SelectMany(d => d.Errors).Select(error => error.Message))
                : e.Message);
        }
        finally
        {
            isWaiting = false;
            await InvokeAsync(StateHasChanged); // External sign-in callback will eventually call this method, so we need to update the UI immediately. See ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK references.
        }
    }

    private async Task ExternalSignIn(string provider)
    {
        try
        {
            pubSubUnsubscribe?.Invoke();
            pubSubUnsubscribe = PubSubService.Subscribe(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, uri => ApplySignInPage(uri?.ToString()));

            var port = localHttpServer.EnsureStarted();

            var redirectUrl = await identityController.GetExternalSignInUri(provider, GetSafeReturnUrl(), port is -1 ? null : port, localHttpServer.CreateExternalSignInNonce(), CurrentCancellationToken);

            await externalNavigationService.NavigateTo(redirectUrl);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
    }

    /// <summary>
    /// Signs in with the sign-in page's address and one-time code an outside provider's sign-in ends with, the icon's
    /// redirect and the one-tap button alike, or shows its error.
    /// </summary>
    private async Task ApplySignInPage(string? uri)
    {
        if (Uri.IsAppRelativeUrl(uri) is false) return;

        var queryIndex = uri.IndexOf('?');
        if (queryIndex < 0) return; // No query string means nothing to apply; `uri[-1..]` would throw.
        var queryParams = AppQueryStringCollection.Parse(uri[queryIndex..]);

        static string? GetValue(object? value)
        {
            var valueAsString = value?.ToString();

            return string.IsNullOrWhiteSpace(valueAsString) ? null : valueAsString;
        }

        queryParams.TryGetValue("return-url", out var returnUrl);
        var returnUrlValue = GetValue(returnUrl);
        ReturnUrlQueryString = Uri.IsAppRelativeUrl(returnUrlValue, requireLeadingSlash: false) ? returnUrlValue : PageUrls.Home;
        queryParams.TryGetValue("email", out var email);
        EmailQueryString = GetValue(email);
        queryParams.TryGetValue("phoneNumber", out var phoneNumber);
        PhoneNumberQueryString = GetValue(phoneNumber);
        queryParams.TryGetValue("otp", out var otp);
        OtpQueryString = GetValue(otp);
        queryParams.TryGetValue("error", out var error);
        ErrorQueryString = null;

        await InvokeAsync(OnInitAsync);

        if (GetValue(error) is string errorKey)
        {
            var message = Localizer[errorKey];
            await InvokeAsync(() => SnackBarService.Error(message.ResourceNotFound ? Localizer[nameof(AppStrings.ExternalSignInUnknownError)] : message));
        }
    }

    private async Task PasswordlessSignIn()
    {
        isWaiting = true;

        try
        {
            var userIds = await webAuthnService.GetWebAuthnConfiguredUserIds();

            var options = await identityController.GetWebAuthnAssertionOptions(new() { UserIds = userIds }, CurrentCancellationToken);

            try
            {
                webAuthnAssertion = await webAuthnService.GetWebAuthnCredential(options);
            }
            catch (Exception ex)
            {
                // we can safely handle the exception thrown here since it mostly because of a timeout or user cancelling the native ui.
                ExceptionHandler.Handle(ex, AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
                webAuthnAssertion = null;
                return;
            }

            await DoSignIn();
        }
        catch (KnownException e)
        {
            webAuthnAssertion = null;
            SnackBarService.Error(e.Message);
        }
        finally
        {
            isWaiting = false;
        }
    }

    private async Task SendOtp(bool resend)
    {
        try
        {
            isWaiting = true;

            CleanModel();

            if (model.Email is null && model.PhoneNumber is null)
            {
                SnackBarService.Error(string.Format(AppStrings.RequiredAttribute_ValidationError, currentTab is SignInPanelTab.Email ? AppStrings.Email : AppStrings.PhoneNumber));
                if (currentTab is SignInPanelTab.Email && emailField is not null)
                {
                    await emailField.FocusAsync();
                }
                else if (phoneField is not null)
                {
                    await phoneField.FocusAsync();
                }
                return;
            }

            if (model.Email is not null && new EmailAddressAttribute().IsValid(model.Email) is false)
            {
                SnackBarService.Error(string.Format(AppStrings.EmailAddressAttribute_ValidationError, AppStrings.Email));
                return;
            }

            if (model.PhoneNumber is not null && new PhoneAttribute().IsValid(model.PhoneNumber) is false)
            {
                SnackBarService.Error(string.Format(AppStrings.PhoneAttribute_ValidationError, AppStrings.PhoneNumber));
                return;
            }

            var request = new IdentityRequestDto { Email = model.Email, PhoneNumber = model.PhoneNumber };

            await identityController.SendOtp(request, GetSafeReturnUrl(), CurrentCancellationToken);

            isOtpSent = true;
            otpSentCount++;
        }
        catch (TooManyRequestsException e)
        {
            isOtpSent = true;
            SnackBarService.Error(e.Message);
        }
        catch (BadRequestException e) when (e.Key == nameof(AppStrings.UserIsNotConfirmed))
        {
            ShowOtpForNewUsers();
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

    private async Task SendTfaToken()
    {
        try
        {
            isWaiting = true;
            if (webAuthnAssertion.HasValue is false)
            {
                CleanModel();

                await identityController.SendTwoFactorToken(model, CurrentCancellationToken);

                // After an SMS code the server texts no second one, and after a passkey the page doesn't know the number.
                if (string.IsNullOrWhiteSpace(model.Otp) && model.PhoneNumber is not null)
                {
                    tfaCodeSentToPhoneNumber = model.PhoneNumber;
                    tfaCodeSentCount++;
                }
            }
            else
            {
                await identityController.VerifyWebAuthAndSendTwoFactorToken(webAuthnAssertion.Value, CurrentCancellationToken);
            }

            SnackBarService.Success(Localizer[nameof(AppStrings.TfaTokenSentMessage)]);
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

    private void CleanModel()
    {
        if (internalSignInPanelType is SignInPanelType.Otp)
        {
            model.Password = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignInRequestDto.Password)));
        }
        else if (internalSignInPanelType is SignInPanelType.Password && isOtpSent is false)
        {
            model.Otp = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignInRequestDto.Otp)));
        }

        if (currentTab is SignInPanelTab.Email)
        {
            model.PhoneNumber = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignInRequestDto.PhoneNumber)));
        }
        else
        {
            model.Email = null;
            validatorRef?.EditContext.NotifyFieldChanged(validatorRef.EditContext.Field(nameof(SignInRequestDto.Email)));
        }
    }

    /// <summary>
    /// Check out <see cref="SignInModalService"/> for more details
    /// </summary>
    private void ShowOtpForNewUsers()
    {
        isNewUser = true;
        isOtpSent = true;
        otpSentCount++;
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        pubSubUnsubscribe?.Invoke();

        await base.DisposeAsync(disposing);
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        showWebAuthn = await webAuthnService.IsWebAuthnAvailable() && (await webAuthnService.GetWebAuthnConfiguredUserIds()).Any();

        StateHasChanged();
    }


    private async Task OnTabChange(BitPivotItem item)
    {
        currentTab = Enum.Parse<SignInPanelTab>(item.Key!);
    }

    private async Task ChangeSignInPanelType(SignInPanelType type)
    {
        internalSignInPanelType = type;
    }
}
