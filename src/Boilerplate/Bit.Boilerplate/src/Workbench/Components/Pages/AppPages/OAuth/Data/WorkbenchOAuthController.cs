//+:cnd:noEmit
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif
using Boilerplate.Shared.Infrastructure.Exceptions;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.OAuth.Data;

/// <summary>
/// The stand-in for the app's <see cref="IOAuthController"/>, which the consent page asks what an app asks for: bit Fabric,
/// declared in the server's settings, asking for its scope on the view's signed-in user, or the app the Case switch picks.
/// An answer goes nowhere, as the app it would go back to isn't here.
/// </summary>
public sealed class WorkbenchOAuthController(WorkbenchScenarioState scenarioState,
                                             IStringLocalizer<WorkbenchStrings> localizer,
                                             IStringLocalizer<AppStrings> appLocalizer
                                             //#if (multitenant == true)
                                             , WorkbenchTenants tenants
                                             //#endif
                                             )
    : WorkbenchStandIn(scenarioState, "oauth"), IOAuthController
{
    public const string CaseSwitch = "case";

    /// <summary>The app asks for a scope the user doesn't hold, so it gets the rest.</summary>
    public const string DeniedScopeCase = "denied-scope";

    /// <summary>The app isn't in the server's settings: it is known by the document at its own address (Client ID Metadata Document).</summary>
    public const string SelfDescribedCase = "self-described";

    /// <summary>The server asks for two-factor before anyone lets an app in.</summary>
    public const string TwoFactorCase = "two-factor";

    /// <summary>An AI tool asks for <c>/dev-mcp</c>, which Authorize asks the user to confirm it's them for (See WorkbenchElevation).</summary>
    public const string DevMcpCase = "dev-mcp";

    public Task<OAuthConsentDto> Review(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        var user = ScenarioState.Scenario.User;
        var appCase = ScenarioState.Scenario.GetSwitch(CaseSwitch);
        var isDevMcp = appCase is DevMcpCase;
        var isSelfDescribed = isDevMcp || appCase is SelfDescribedCase;
        var selfDescribedHost = isDevMcp ? "ai.example.com" : "notes.example.com";

        OAuthConsentDto Consent() => appCase is TwoFactorCase ? throw new BadRequestException(appLocalizer[nameof(AppStrings.OAuthErrorTwoFactorRequired)]) : new()
        {
            ClientName = isSelfDescribed ? selfDescribedHost : "bit Fabric",
            ClientOrigin = isSelfDescribed ? $"https://{selfDescribedHost}" : "https://bitfabric.co",
            RedirectUri = isSelfDescribed ? "http://127.0.0.1:43210/callback" : "https://bitfabric.co/oauth/callback",
            IsPreRegistered = isSelfDescribed is false,
            Resource = $"https://app.example.com{(isDevMcp ? "/dev-mcp" : BitFabricPaths.Prefix)}",
            Scopes = [isDevMcp ? OAuthScopes.DevMcp : OAuthScopes.BitFabric],
            DeniedScopes = appCase is DeniedScopeCase ? [OAuthScopes.DevMcp] : [],
            ElevatedAccessRequired = isDevMcp,
            UserId = WorkbenchClaims.UserIdOf(user),
            UserName = WorkbenchDemoUsers.Find(user).Email,
            //#if (multitenant == true)
            TenantId = tenants.Current?.Id,
            TenantName = tenants.Current?.Title
            //#endif
        };

        // The server always answers with an app or refuses, so Empty has nothing of its own.
        return Load("consent", Consent, Consent, cancellationToken);
    }

    public Task<OAuthApprovalDto> Approve(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken) => LeavesTheApp(cancellationToken);

    public Task<OAuthApprovalDto> Deny(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken) => LeavesTheApp(cancellationToken);

    /// <summary>Either answer sends the browser to the asking app's own address, which a view has none of.</summary>
    private Task<OAuthApprovalDto> LeavesTheApp(CancellationToken cancellationToken, [System.Runtime.CompilerServices.CallerMemberName] string source = "")
        => Save<OAuthApprovalDto>(() => throw new BadRequestException(localizer[nameof(WorkbenchStrings.OAuthLeavesNote)]), cancellationToken, source);
}
