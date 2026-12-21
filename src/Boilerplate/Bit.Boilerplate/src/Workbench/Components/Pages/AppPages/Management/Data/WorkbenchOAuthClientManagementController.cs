using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The stand-in for the app's <see cref="IOAuthClientManagementController"/>: the apps users let act for them, one declared in
/// the server's settings and two that describe themselves, with how many grants each holds. A view's cut-off stays there.
/// </summary>
public sealed class WorkbenchOAuthClientManagementController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "oauth-clients"), IOAuthClientManagementController
{
    private readonly List<OAuthClientDto> clients =
    [
        new() { ClientId = "bitfabric.co", ClientName = "bit Fabric", Origin = "https://bitfabric.co", RedirectUris = ["https://bitfabric.co/oauth/callback"], Kind = OAuthClientKind.Configured, ActiveGrants = 12 },
        new() { ClientId = "https://notes.example.com/oauth/client.json", ClientName = "Example Notes", Origin = "https://notes.example.com", RedirectUris = ["https://notes.example.com/callback"], Kind = OAuthClientKind.MetadataDocument, ActiveGrants = 4 },
        new() { ClientId = "https://calendar.example.org/client-metadata.json", ClientName = "Example Calendar", Origin = "https://calendar.example.org", RedirectUris = ["https://calendar.example.org/auth"], Kind = OAuthClientKind.MetadataDocument, ActiveGrants = 1 }
    ];

    public Task<List<OAuthClientDto>> GetAllClients(CancellationToken cancellationToken)
        => Load("list", () => clients.Where(client => client.ActiveGrants > 0 || client.Kind is OAuthClientKind.Configured).ToList(), () => [], cancellationToken);

    public Task<int> RevokeGrants(RevokeOAuthClientRequestDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var client = clients.Single(client => client.ClientId == request.ClientId);
            var revoked = client.ActiveGrants;
            client.ActiveGrants = 0;
            return revoked;
        }, cancellationToken);
}
