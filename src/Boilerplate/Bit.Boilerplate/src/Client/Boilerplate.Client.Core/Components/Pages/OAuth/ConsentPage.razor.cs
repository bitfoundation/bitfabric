//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.OAuth;

/// <summary>
/// Everything shown here is described by the server, never read from the query string: a client name taken from the url
/// this page was reached by would be a phishing vector.
/// </summary>
public partial class ConsentPage
{
    [AutoInject] private IOAuthController oauthController = default!;
    [AutoInject] private IExternalNavigationService externalNavigationService = default!;

    /// <summary>Bound off the query string /oauth/authorize redirected here with; names are the wire names.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "client_id")]
    public string? ClientId { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "redirect_uri")]
    public string? RedirectUri { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "response_type")]
    public string? ResponseType { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "scope")]
    public string? Scope { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "state")]
    public string? State { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "code_challenge")]
    public string? CodeChallenge { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "code_challenge_method")]
    public string? CodeChallengeMethod { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "resource")]
    public string? Resource { get; set; }

    //#if (multitenant == true)
    /// <summary>
    /// A string, not a <see cref="Guid"/>: the server tolerates a malformed value and forwards it, and a typed
    /// parameter would throw while binding, before this page could show the error.
    /// </summary>
    [Parameter, SupplyParameterFromQuery(Name = "tenant_id")]
    public string? TenantId { get; set; }
    //#endif

    /// <summary>Set when the client or its redirect uri could not be identified - there is nowhere safe to go back to.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "error")]
    public string? ErrorQueryString { get; set; }

    private bool isLoading = true;
    private bool isSubmitting;
    private bool twoFactorRequired;
    private string? error;
    private string? leftFor;
    private OAuthConsentDto? consent;

    /// <summary>
    /// The session the latest Review was asked for. The page sits in the app's layout, whose account menu switches the
    /// tenant or the account while it is open, so whatever the session becomes is reviewed again before it can answer.
    /// </summary>
    private ClaimsPrincipal? reviewedSession;

    /// <summary>Bumped by every Review, so an answer that arrives after a newer Review started is dropped.</summary>
    private int reviewVersion;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (string.IsNullOrEmpty(ErrorQueryString) is false)
        {
            error = DescribeError(ErrorQueryString);
            isLoading = false;
        }
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (error is not null)
            return;

        AuthManager.AuthenticationStateChanged += AuthManager_AuthenticationStateChanged;

        await Review();
    }

    /// <summary>
    /// A tenant switch, another account, a sign out: the consent shown is for a session that no longer is, so it is asked
    /// again. A token refresh and a confirmation that it's them change nothing that is compared (See IsReviewed), so they
    /// ask nothing.
    /// </summary>
    private async void AuthManager_AuthenticationStateChanged(Task<AuthenticationState> task)
    {
        try
        {
            var session = (await task).User;

            await InvokeAsync(async () =>
            {
                if (leftFor is not null || IsReviewed(session))
                    return;

                await Review();
            });
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp);
        }
    }

    /// <summary>Whether the consent shown is for this session. How long it stays elevated changes nothing a consent shows.</summary>
    private bool IsReviewed(ClaimsPrincipal session) => session.IsTheSame(reviewedSession, AppClaimTypes.ELEVATED_SESSION);

    /// <summary>
    /// Asks the server what an approval would grant the session as it is now, hiding the buttons until it answers. Signed
    /// out, the page goes to the sign-in page, which brings the user back here.
    /// </summary>
    private async Task Review()
    {
        var version = ++reviewVersion;
        // Throws once the page is gone, so a page that was left never sends the browser anywhere.
        var cancellationToken = CurrentCancellationToken;

        var session = (await AuthManager.GetAuthenticationStateAsync()).User;

        if (version != reviewVersion || cancellationToken.IsCancellationRequested)
            return;

        if (session.IsAuthenticated() is false)
        {
            // Relative, query string and all: the sign-in page only honours an app-relative return url.
            var returnUrl = NavigationManager.GetRelativePath();
            NavigationManager.NavigateTo($"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(returnUrl)}", replace: true);
            return;
        }

        reviewedSession = session;
        // Before BuildRequest: Review is asked with the request's own tenant_id, never with what an earlier consent named.
        consent = null;
        error = null;
        twoFactorRequired = false;
        isLoading = true;
        StateHasChanged();

        try
        {
            var reviewed = await oauthController.Review(BuildRequest(), cancellationToken);

            if (version == reviewVersion)
            {
                consent = reviewed;
            }
        }
        catch (BadRequestException exception) when (exception.Key == nameof(AppStrings.OAuthErrorTwoFactorRequired))
        {
            if (version == reviewVersion)
            {
                twoFactorRequired = true;
            }
        }
        catch (KnownException exception)
        {
            if (version == reviewVersion)
            {
                error = exception.Message;
            }
        }
        finally
        {
            if (version == reviewVersion)
            {
                isLoading = false;
                StateHasChanged();
            }
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing)
        {
            AuthManager.AuthenticationStateChanged -= AuthManager_AuthenticationStateChanged;
        }

        await base.DisposeAsync(disposing);
    }

    /// <summary>
    /// The settings' two-factor section, which brings the user back here once it is on and this session signed in with it
    /// (See TwoFactorSection.ReturnUrl): the request travels in this page's query string, so coming back resumes it.
    /// </summary>
    private string GetTurnOnTwoFactorUrl()
        => $"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}?return-url={Uri.EscapeDataString(NavigationManager.GetRelativePath())}";

    private Task Approve() => Submit(oauthController.Approve, elevatedAccessRequired: consent?.ElevatedAccessRequired is true);

    private Task Deny() => Submit(oauthController.Deny);

    // Either answer is a server call whose reply is where the browser goes next; only the call differs.
    private async Task Submit(Func<OAuthAuthorizeRequestDto, CancellationToken, Task<OAuthApprovalDto>> answer, bool elevatedAccessRequired = false)
    {
        if (isSubmitting || consent is null) return;

        var clicked = consent;
        isSubmitting = true;

        try
        {
            // Before the session is read, which the confirmation renews. Closing the prompt leaves the request unanswered.
            if (elevatedAccessRequired && await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
                return;

            var session = (await AuthManager.GetAuthenticationStateAsync()).User;

            // Reviewed again since the click: the consent shown next is answered on its own click.
            if (consent != clicked)
                return;

            // The event saying the session changed can still be on its way, from another tab for example: the request is
            // reviewed again for the session as it is, rather than answered for the one the page shows.
            if (IsReviewed(session) is false)
            {
                await Review();
                return;
            }

            var result = await answer(BuildRequest(), CurrentCancellationToken);

            await LeaveFor(result.RedirectUrl);
        }
        catch (BadRequestException exception) when (exception.Key == nameof(AppStrings.OAuthErrorAccountChanged))
        {
            // Another account took this browser's session between the check above and the call: shown again for it.
            await Review();
            throw;
        }
        finally
        {
            isSubmitting = false;
        }
    }

    /// <summary>
    /// The destination belongs to the client: a hard navigation in a browser, but a hybrid WebView can follow neither a
    /// private-use scheme nor a loopback listener, so it goes to the OS and this page stays on <see cref="leftFor"/>.
    /// </summary>
    private async Task LeaveFor(string redirectUrl)
    {
        if (AppPlatform.IsBlazorHybrid is false)
        {
            NavigationManager.NavigateTo(redirectUrl, forceLoad: true, replace: true);
            return;
        }

        await externalNavigationService.NavigateTo(redirectUrl);

        leftFor = redirectUrl;
    }

    private OAuthAuthorizeRequestDto BuildRequest() => new()
    {
        ClientId = ClientId,
        RedirectUri = RedirectUri,
        ResponseType = ResponseType,
        Scope = Scope,
        State = State,
        CodeChallenge = CodeChallenge,
        CodeChallengeMethod = CodeChallengeMethod,
        Resource = Resource,
        //#if (multitenant == true)
        TenantId = TenantIdToAnswerWith(TenantId, consent),
        //#endif
        UserId = consent?.UserId
    };

    //#if (multitenant == true)
    /// <summary>
    /// Review is asked with the request's own <c>tenant_id</c>; every answer after it with the tenant Review named,
    /// <see cref="Guid.Empty"/> for none, whatever the query says: the session may have switched tenants since, in another
    /// tab, and a blank <c>tenant_id</c> would otherwise let Approve take the one it is in by then.
    /// </summary>
    public static string? TenantIdToAnswerWith(string? requestedTenantId, OAuthConsentDto? consent)
        => consent is null ? requestedTenantId : (consent.TenantId ?? Guid.Empty).ToString();
    //#endif

    /// <summary>The only failures that reach this page rather than the client.</summary>
    private string DescribeError(string errorCode) => errorCode switch
    {
        "invalid_client" => Localizer[nameof(AppStrings.OAuthErrorInvalidClient)],
        "invalid_redirect_uri" => Localizer[nameof(AppStrings.OAuthErrorInvalidRedirectUri)],
        _ => Localizer[nameof(AppStrings.OAuthErrorInvalidRequest)]
    };

    /// <summary>The name a scope is shown under, for one that covers more than one thing; null for the rest.</summary>
    private string? ScopeTitle(string scope) => scope switch
    {
        OAuthScopes.BitFabric => Localizer[nameof(AppStrings.OAuthScopeBitFabricTitle)],
        _ => (string?)null
    };

    private string ScopeDescription(string scope) => scope switch
    {
        OAuthScopes.DevMcp => Localizer[nameof(AppStrings.OAuthScopeDevMcpDescription)],
        OAuthScopes.BitFabric => Localizer[nameof(AppStrings.OAuthScopeBitFabricDescription)],
        //#if (signalR == true)
        OAuthScopes.Chat => Localizer[nameof(AppStrings.OAuthScopeChatDescription)],
        //#endif
        _ => scope
    };

    /// <summary>
    /// What a scope covers today, listed under its description. The <c>bitfabric</c> scope grows as bit Fabric reads more
    /// under the same approval, so the list says what an approval given now lets it read.
    /// </summary>
    private string[] ScopeCoverage(string scope) => scope switch
    {
        OAuthScopes.BitFabric => [Localizer[nameof(AppStrings.OAuthScopeBitFabricHealthReport)], Localizer[nameof(AppStrings.OAuthScopeBitFabricSettings)]],
        _ => []
    };
}
