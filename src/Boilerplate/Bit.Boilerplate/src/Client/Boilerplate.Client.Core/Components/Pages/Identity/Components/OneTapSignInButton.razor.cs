namespace Boilerplate.Client.Core.Components.Pages.Identity.Components;

/// <summary>
/// The one-tap button under the sign-in and sign-up pages' main button: Google's own button on the web, which shows the
/// account's name and picture in Chrome and Edge, and the device's own sheet in the native apps (See <see cref="IOneTapSignInService"/>).
/// Either hands the server an ID token, which answers with the sign-in page's address and its one-time code.
/// On a phone, the button stays at the bottom of the screen.
/// </summary>
public partial class OneTapSignInButton
{
    private bool isWaiting;
    private bool showsGoogleButton;
    private bool providersApplied;
    private string? nativeProvider;
    private ElementReference googleButtonRef;
    private IOneTapSignInService? nativeSignIn;
    private DotNetObjectReference<OneTapSignInButton>? dotnetObj;

    [Parameter] public bool IsSignUp { get; set; }
    [Parameter] public bool IsWaiting { get; set; }
    [Parameter] public string? ReturnUrl { get; set; }

    /// <summary>The providers the server offers, which the page loads; null while they load.</summary>
    [Parameter] public string[]? Providers { get; set; }

    /// <summary>The sign-in page's address with its one-time code, as an outside provider's sign-in ends.</summary>
    [Parameter] public EventCallback<string> OnSignInPage { get; set; }

    [AutoInject] private ClientCoreSettings settings = default!;
    [AutoInject] private IIdentityController identityController = default!;

    // The native button's room is kept while the providers load, so it doesn't push the page's own content down as it appears.
    private bool WaitsForNativeProvider => Providers is null && nativeSignIn is { IsSupported: true };

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        nativeSignIn = ScopedServices.GetService<IOneTapSignInService>();

        // Google's script runs in a browser, not in a native app's WebView.
        showsGoogleButton = AppPlatform.IsBlazorHybrid is false && string.IsNullOrWhiteSpace(settings.GoogleClientId) is false;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The providers come with the first render, when the page kept them from its pre-render, or after it.
        if (Providers is null || providersApplied) return;

        providersApplied = true;

        await WrapHandled(ApplyProviders)();
    }

    private async Task ApplyProviders()
    {
        if (showsGoogleButton)
        {
            if (Providers!.Contains("Google"))
            {
                dotnetObj = DotNetObjectReference.Create(this);
                showsGoogleButton = await JSRuntime.InvokeAsync<bool>("GoogleSignIn.render", googleButtonRef, settings.GoogleClientId, IsSignUp, CultureInfo.CurrentUICulture.Name,
                    CurrentDesignSystem.PillButtons ? "pill" : "rectangular", dotnetObj);
            }
            else
            {
                showsGoogleButton = false;
            }

            if (showsGoogleButton is false) StateHasChanged();

            return;
        }

        if (nativeSignIn is { IsSupported: true } && Providers!.Contains(nativeSignIn.Provider))
        {
            nativeProvider = nativeSignIn.Provider;
        }

        StateHasChanged();
    }

    [JSInvokable(nameof(SignIn))]
    public async Task SignIn(string idToken)
    {
        await InvokeAsync(WrapHandled(() => SignIn("Google", idToken, fullName: null)));
    }

    private async Task NativeSignIn()
    {
        if (await nativeSignIn!.SignIn(CurrentCancellationToken) is not { } result) return;

        await SignIn(nativeSignIn.Provider, result.IdToken, result.FullName);
    }

    private async Task SignIn(string provider, string idToken, string? fullName)
    {
        isWaiting = true;
        StateHasChanged();

        try
        {
            var signInPage = await identityController.SignInWithIdToken(new() { Provider = provider, IdToken = idToken, FullName = fullName, ReturnUrl = ReturnUrl }, CurrentCancellationToken);

            await OnSignInPage.InvokeAsync(signInPage);
        }
        finally
        {
            isWaiting = false;
            StateHasChanged();
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (showsGoogleButton && dotnetObj is not null)
        {
            try
            {
                await JSRuntime.InvokeVoidAsync("GoogleSignIn.dispose", googleButtonRef);
            }
            catch (JSDisconnectedException) { } // The circuit is gone, and the page's listener with it.
        }

        dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
