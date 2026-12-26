using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class TenantDomainsServeOnlyOnceVerifiedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A tenant's custom domain is only a claim until a TXT record under it holds the token the app gave that tenant: until
    /// then the domain serves no tenant and isn't trusted as an origin. Anyone may claim a domain, so a claim can't keep its
    /// real owner out: the tenant that verifies it first keeps it, and a later claim can't verify it. Changing the domain
    /// starts over with a new token. Once verified, whoever opens the domain gets the tenant's own pages, and so does an AI
    /// agent that connects there, whose request names no origin.
    /// </summary>
    [TestMethod]
    public async Task TenantDomainsServeOnlyOnceVerified()
    {
        var cancellationToken = TestContext.CancellationToken;
        var dns = new FakeDomainVerification();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<DomainVerification>(dns)), configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["WebAppUrl"] = null; // As a deployment that serves the api and the app at one address has it.
        }).Start(cancellationToken);

        var domain = $"shop-{Guid.NewGuid():N}.com";
        var origin = new Uri($"https://{domain}");
        var tenantProvider = server.ApiApp.Services.GetRequiredService<TenantProvider>();

        // A squatter claims the domain first, and never verifies it.
        await using var squatterClient = server.CreateAppClient();
        var (squatterEmail, _) = await TestAccountUtils.CreateAndSignIn(squatterClient, cancellationToken);
        await TestAccountUtils.Elevate(squatterClient, squatterEmail, cancellationToken);
        var squatter = await squatterClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}", Domain = domain }, cancellationToken);
        Assert.IsTrue(await squatterClient.AuthManager.SwitchTenant(squatter.Id, cancellationToken));

        // The owner claims it too.
        await using var ownerClient = server.CreateAppClient();
        var (ownerEmail, _) = await TestAccountUtils.CreateAndSignIn(ownerClient, cancellationToken);
        await TestAccountUtils.Elevate(ownerClient, ownerEmail, cancellationToken);
        var ownerTenants = ownerClient.GetController<ITenantController>();
        var owner = await ownerTenants.Create(new() { Name = $"t{Guid.NewGuid():N}", Domain = domain.ToUpperInvariant(), AccentColor = "#aa3366" }, cancellationToken);
        Assert.IsTrue(await ownerClient.AuthManager.SwitchTenant(owner.Id, cancellationToken));

        Assert.AreEqual(domain, owner.Domain);
        Assert.IsNotNull(owner.DomainVerificationToken);
        Assert.AreNotEqual(squatter.DomainVerificationToken, owner.DomainVerificationToken, "Two claims of a domain got the same token.");
        Assert.IsNull(owner.DomainVerifiedOn);
        Assert.IsFalse(tenantProvider.IsVerifiedDomain(origin), "A domain was trusted before anyone proved it theirs.");
        Assert.AreEqual(HttpStatusCode.BadRequest, (await ConnectAgent(server, domain, cancellationToken)).StatusCode);

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => ownerTenants.VerifyDomain(cancellationToken), "A domain was verified with no TXT record.");

        // Only the owner can write the domain's DNS.
        dns.Publish(owner.GetDomainVerificationRecordName()!, owner.DomainVerificationToken!);
        var verified = await ownerTenants.VerifyDomain(cancellationToken);

        Assert.IsNotNull(verified.DomainVerifiedOn);
        Assert.IsTrue(tenantProvider.IsVerifiedDomain(origin));
        Assert.IsFalse(tenantProvider.IsVerifiedDomain(new Uri($"http://{domain}")), "A verified domain was trusted over plain http.");
        Assert.IsTrue(await AllowsCrossOriginRequests(server, origin, cancellationToken), "The api refused the verified domain's web app.");
        Assert.Contains("--bit-clr-pri:#aa3366", (await OpenPage(server, domain, cancellationToken)).ToLowerInvariant(), "The domain doesn't show its tenant.");
        Assert.StartsWith($"{origin}oauth-consent", (await ConnectAgent(server, domain, cancellationToken)).Location, "An agent can't connect on the domain.");

        dns.Publish(squatter.GetDomainVerificationRecordName()!, squatter.DomainVerificationToken!);
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => squatterClient.GetController<ITenantController>().VerifyDomain(cancellationToken),
            "A second tenant took a domain another had verified.");
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => squatterClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}", Domain = domain }, cancellationToken),
            "A verified domain could be claimed again.");

        // A new domain starts over: the old one stops serving the tenant, and the new one waits for its own record.
        var otherDomain = $"shop-{Guid.NewGuid():N}.com";
        verified.Domain = otherDomain;
        var moved = await ownerTenants.Update(verified, cancellationToken);

        Assert.IsNull(moved.DomainVerifiedOn);
        Assert.AreNotEqual(owner.DomainVerificationToken, moved.DomainVerificationToken);
        Assert.IsFalse(tenantProvider.IsVerifiedDomain(origin));
        Assert.IsFalse(tenantProvider.IsVerifiedDomain(new Uri($"https://{otherDomain}")));
        Assert.IsFalse(await AllowsCrossOriginRequests(server, origin, cancellationToken));
    }

    private static async Task<bool> AllowsCrossOriginRequests(AppTestServer server, Uri origin, CancellationToken cancellationToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "api/v1/User/GetCurrentUser");
        preflight.Headers.Add("Origin", origin.GetLeftPart(UriPartial.Authority));
        preflight.Headers.Add("Access-Control-Request-Method", "GET");

        using var response = await httpClient.SendAsync(preflight, cancellationToken);

        return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed) && allowed.Contains(origin.GetLeftPart(UriPartial.Authority));
    }

    private static async Task<string> OpenPage(AppTestServer server, string domain, CancellationToken cancellationToken)
    {
        using var httpClient = new HttpClient();
        using var request = RequestTo(domain, new Uri(server.WebAppAddress, $"{(CultureInfoManager.InvariantGlobalization ? "" : "/en-US")}{PageUrls.Terms}"));
        using var response = await httpClient.SendAsync(request, cancellationToken);

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static async Task<(HttpStatusCode StatusCode, string? Location)> ConnectAgent(AppTestServer server, string domain, CancellationToken cancellationToken)
    {
        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        using var request = RequestTo(domain, new Uri(server.ApiAppAddress, "oauth/authorize"));
        using var response = await httpClient.SendAsync(request, cancellationToken);

        return (response.StatusCode, response.Headers.Location?.ToString());
    }

    /// <summary>As the proxy in front of a deployment hands on a request to https://<paramref name="domain"/>.</summary>
    private static HttpRequestMessage RequestTo(string domain, Uri address)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Host = domain;
        request.Headers.Add("X-Forwarded-Proto", "https");

        return request;
    }

    private sealed class FakeDomainVerification : DomainVerification
    {
        private readonly ConcurrentDictionary<string, string> records = new(StringComparer.OrdinalIgnoreCase);

        public void Publish(string recordName, string value) => records[recordName] = value;

        public override Task<bool> IsVerified(string recordName, string token, CancellationToken cancellationToken)
        {
            return Task.FromResult(records.TryGetValue(recordName, out var value) && value == token);
        }
    }
}
