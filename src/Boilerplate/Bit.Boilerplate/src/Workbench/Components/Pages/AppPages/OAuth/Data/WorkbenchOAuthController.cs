//+:cnd:noEmit
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.OAuth.Data;

/// <summary>
/// The stand-in for the app's <see cref="IOAuthController"/>, which the consent page asks what an app asks for: bit Fabric,
/// declared in the server's settings, asking for its scope on the view's signed-in user. An answer goes nowhere, as the
/// app it would go back to isn't here.
/// </summary>
public sealed class WorkbenchOAuthController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchStandIn(scenarioState, "oauth"), IOAuthController
{
    public Task<OAuthConsentDto> Review(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        var user = ScenarioState.Scenario.User;

        return Load("consent", () => new OAuthConsentDto
        {
            ClientName = "bit Fabric",
            ClientOrigin = "https://bitfabric.co",
            RedirectUri = "https://bitfabric.co/oauth/callback",
            IsPreRegistered = true,
            Resource = $"https://app.example.com{BitFabricPaths.Prefix}",
            Scopes = [OAuthScopes.BitFabric],
            UserId = WorkbenchClaims.UserIdOf(user),
            UserName = WorkbenchDemoUsers.Find(user).Email,
            //#if (multitenant == true)
            TenantId = WorkbenchClaims.TenantId,
            TenantName = localizer[WorkbenchDemoUsers.TenantKeys[0]],
            //#endif
        }, () => new OAuthConsentDto(), cancellationToken);
    }

    public Task<OAuthApprovalDto> Approve(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<OAuthApprovalDto> Deny(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();
}
