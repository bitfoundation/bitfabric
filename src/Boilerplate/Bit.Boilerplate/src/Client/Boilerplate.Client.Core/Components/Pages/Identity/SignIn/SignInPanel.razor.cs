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
    // Loaded once for the providers' row and the one-tap button: the api client carries the pre-rendered answer over, which only one call can take.
    private string[]? externalProviders;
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
    [Parameter] public SignInPanelType SignInPanelType { get; set; } // Where the panel starts; its user can switch.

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
        // CleanModel keeps only the identifier of the tab picked, so the tab follows the one the url came with.
        currentTab = string.IsNullOrWhiteSpace(model.Email) && string.IsNullOrWhiteSpace(model.PhoneNumber) is false ? SignInPanelTab.Phone : SignInPanelTab.Email;

        if (InPrerenderSession is false)
        {
            model.RememberMe = await AuthManager.GetRememberMe();
        }

        if (string.IsNullOrWhiteSpace(OtpQueryString) is false)
        {
            CloseTfaAndOtpPanels(); // An open code box would cut the long token to six digits.
            model.Otp = OtpQueryString;

            var hasIdentifier = string.IsNullOrWhiteSpace(model.Email) is false || string.IsNullOrWhiteSpace(model.PhoneNumber) is false;

            isWaiting = InPrerenderSession && hasIdentifier; // The page is drawn busy until the app runs and signs in.

            if (InPrerenderSession is false && hasIdentifier)
            {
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

        try
        {
            externalProviders ??= await identityController.GetSupportedExternalAuthSchemes(CurrentCancellationToken);
        }
        catch
        {
            // The providers' row stops waiting for them; the error still reaches the app's handler.
            externalProviders = [];
            throw;
        }
    }

    private async Task HideTfaAndOtpPanels(LocationChangingContext args)
    {
        // We're treating OtpPanel and TfaPanel as modal dialogs. This means that no matter where the user tries to navigate,
        // we will block the navigation and close either the TfaPanel or OtpPanel if it's visible.
        // The exceptions are a successful sign-in and a link, which says where the user wants to go.
        if (successfulSignIn || args.IsNavigationIntercepted)
            return;

        args.PreventNavigation();

        CloseTfaAndOtpPanels();

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>What SignInModal does as the user goes back: its dialog, not the router, hears of it (See HideTfaAndOtpPanels).</summary>
    public bool GoBack()
    {
        if (isOtpSent is false && requiresTwoFactor is false) return false;

        CloseTfaAndOtpPanels();
        StateHasChanged();
        return true;
    }

    private void CloseTfaAndOtpPanels()
    {
        webAuthnAssertion = null;

        isNewUser = false;

        isOtpSent = false;
        model.Otp = null;

        requiresTwoFactor = false;
        model.TwoFactorCode = null;
        tfaCodeSentToPhoneNumber = null;
    }

    /// <summary>The second step sends the first step's code again, which can run out meanwhile.</summary>
    private void StartOverAfterExpiredCode()
    {
        CloseTfaAndOtpPanels();
        SnackBarService.Error(Localizer[nameof(AppStrings.SignInTookTooLong)]);
    }

    private async Task Submit()
    {
        if (isWaiting) return; // The code's last digit submits, and so does an Enter right after it.

        if (internalSignInPanelType is SignInPanelType.Otp && isOtpSent is false && requiresTwoFactor is false)
        {
            await SendOtp(resend: true);
        }
        else
        {
            await DoSignIn();
        }
    }

    private async Task DoSignIn()
    {
        var codeName = Localizer[nameof(AppStrings.Code)];
        if (isOtpSent && validatorRef?.Require(nameof(SignInRequestDto.Otp), model.Otp, codeName) is false) return;
        if (requiresTwoFactor && validatorRef?.Require(nameof(SignInRequestDto.TwoFactorCode), model.TwoFactorCode, codeName) is false) return;

        isWaiting = true;
        successfulSignIn = false;

        await InvokeAsync(StateHasChanged); // External sign-in callback will eventually call this method, so we need to update the UI immediately. See ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK references.

        try
        {
            if (webAuthnAssertion.HasValue)
            {
                SignInResponseDto response;

                try
                {
                    response = await identityController.VerifyWebAuthAndSignIn(new VerifyWebAuthnAndSignInRequestDto
                    {
                        ClientResponse = webAuthnAssertion.Value,
                        TfaCode = model.TwoFactorCode
                    }, CurrentCancellationToken);
                }
                catch
                {
                    CloseTfaAndOtpPanels(); // A passkey's answer works once, so the next try starts from the first form.
                    throw;
                }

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
        catch (BadRequestException e) when (requiresTwoFactor && e.Key == nameof(AppStrings.ExpiredToken))
        {
            StartOverAfterExpiredCode();
        }
        catch (KnownException e)
        {
            // To disable the sign-in button until a specific time after a user lockout, use the value of `e.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn)`.
            var codeField = requiresTwoFactor ? nameof(SignInRequestDto.TwoFactorCode) : isOtpSent ? nameof(SignInRequestDto.Otp) : null;

            if (codeField is null || validatorRef?.DisplayRefusedCode(codeField, e) is not true)
            {
                SnackBarService.Error(e.Message);
            }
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

        // An error comes without the page the user was going to or the email they typed, so the form stays as it is.
        if (queryParams.TryGetValue("error", out var error) && GetValue(error) is string errorKey)
        {
            var message = Localizer[errorKey];
            await InvokeAsync(() => SnackBarService.Error(message.ResourceNotFound ? Localizer[nameof(AppStrings.ExternalSignInUnknownError)] : message));
            return;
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
        ErrorQueryString = null;

        await InvokeAsync(OnInitAsync);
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

            if (validatorRef is not null && await IsIdentifierValid(validatorRef) is false) return;

            if (isNewUser is false)
            {
                await identityController.SendOtp(new() { Email = model.Email, PhoneNumber = model.PhoneNumber }, GetSafeReturnUrl(), CurrentCancellationToken);
            }
            else if (string.IsNullOrWhiteSpace(model.Email) is false)
            {
                // SendOtp would remove the password just typed for the new account.
                await identityController.SendConfirmEmailToken(new() { Email = model.Email, ReturnUrl = GetSafeReturnUrl() }, CurrentCancellationToken);
            }
            else
            {
                await identityController.SendConfirmPhoneToken(new() { PhoneNumber = model.PhoneNumber }, CurrentCancellationToken);
            }

            if (isOtpSent)
            {
                validatorRef?.EmptyCode(nameof(SignInRequestDto.Otp));
                SnackBarService.Success(Localizer[nameof(AppStrings.SuccessfulSendTokenMessage)]);
            }

            isOtpSent = true;
            otpSentCount++;
        }
        catch (TooManyRequestsException e) when (e.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out _)) // The rate limiter's own refusal names no wait: no code was sent.
        {
            isOtpSent = true;
            isNewUser |= e.Key is nameof(AppStrings.WaitForEmailTokenRequestResendDelay) or nameof(AppStrings.WaitForPhoneNumberTokenRequestResendDelay); // The code already sent confirms the account.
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

    /// <summary>
    /// Says what is wrong with the email or the phone number under its own field, and puts the cursor there.
    /// </summary>
    private async Task<bool> IsIdentifierValid(AppDataAnnotationsValidator validator)
    {
        var isEmail = currentTab is SignInPanelTab.Email;

        if (isEmail
            ? validator.Require(nameof(SignInRequestDto.Email), model.Email, AppStrings.Email) is false
            : validator.Require(nameof(SignInRequestDto.PhoneNumber), model.PhoneNumber, AppStrings.PhoneNumber) is false) return false;

        var field = validator.EditContext.Field(isEmail ? nameof(SignInRequestDto.Email) : nameof(SignInRequestDto.PhoneNumber));

        validator.EditContext.NotifyFieldChanged(field);

        if (validator.EditContext.IsValid(field)) return true;

        if (isEmail && emailField is not null)
        {
            await emailField.FocusAsync();
        }
        else if (phoneField is not null)
        {
            await phoneField.FocusAsync();
        }

        return false;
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

            validatorRef?.EmptyCode(nameof(SignInRequestDto.TwoFactorCode));
            SnackBarService.Success(Localizer[nameof(AppStrings.SuccessfulSendTokenMessage)]);
        }
        catch (BadRequestException e) when (e.Key == nameof(AppStrings.ExpiredToken))
        {
            StartOverAfterExpiredCode();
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
