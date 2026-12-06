using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class TenantNamesCannotTakeTheDeploymentsHostTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A store's name is the sub-domain it answers on and its custom domain is matched against the request's host, so a
    /// store anyone may create must not take a host the deployment answers on: a listed name, the first label of the
    /// deployment's own host, that host's zone or the zone of a wildcard origin. A store that took one would answer every
    /// anonymous request to it.
    /// </summary>
    [TestMethod]
    public async Task TenantNamesCannotTakeTheDeploymentsHost()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            // A deployment on a tenant's sub-domain host, and one that trusts every sub-domain of its zone.
            configuration["TrustedOrigins:0"] = "https://acme.myapp.com";
            configuration["TrustedOrigins:1"] = "https://*.wildapp.com";
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var tenantController = client.GetController<ITenantController>();

        foreach (var name in (string[])[.. ReservedTenantNames.Names.Where(name => name == name.ToLowerInvariant()), "acme"])
        {
            await Assert.ThrowsAsync<ResourceValidationException>(() => tenantController.Create(new() { Name = name }, cancellationToken),
                $"A store named '{name}' would take a host the deployment answers on.");
        }

        foreach (var domain in new[] { "myapp.com", "other.myapp.com", "acme.wildapp.com", "wildapp.com" })
        {
            await Assert.ThrowsAsync<ResourceValidationException>(() => tenantController.Create(new() { Name = $"t{Guid.NewGuid():N}", Domain = domain }, cancellationToken),
                $"A store whose domain is '{domain}' would answer for the deployment.");
        }

        // The controls: an ordinary name, and a domain of another zone that only looks close.
        var ordinary = await tenantController.Create(new() { Name = $"t{Guid.NewGuid():N}", Domain = $"notmyapp-{Guid.NewGuid():N}.com" }, cancellationToken);

        Assert.AreNotEqual(Guid.Empty, ordinary.Id);
    }
}
