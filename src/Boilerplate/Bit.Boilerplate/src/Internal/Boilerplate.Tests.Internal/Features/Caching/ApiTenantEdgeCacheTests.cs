using System.Net.Http.Headers;

namespace Boilerplate.Tests.Internal.Features.Caching;

/// <summary>
/// A signed-in member's catalogue through Cloudflare's edge on Sales. The app names her tenant in the url of the GETs it
/// sends, the api answers such a url only to that tenant's members, and the edge keeps the answer, a request carrying an
/// Authorization header included. src/Tests' AUrlNamingATenantAnswersOnlyItsMembers covers the server; what only a
/// deployment has is Cloudflare.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public class ApiTenantEdgeCacheTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AMembersCatalogue_Should_ComeFromTheEdge_AndAUrlNamingHerStore_ShouldTurnAwayAnyoneElse()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var apiClient = DeployedApiClientProvider.CreateApiClientFor(DeployedApps.Sales);
        var authManager = apiClient.Services.GetRequiredService<AuthManager>();

        await authManager.SignIn(new() { Email = WillowUser.Email, Password = WillowUser.Password }, cancellationToken);

        try
        {
            var accessToken = await apiClient.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();
            var tenantId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetTenantId();

            Assert.IsNotNull(tenantId, "WillowUser signed in without a tenant, so nothing below is about a member's catalogue.");

            // A query key of its own, so nobody else's answer is on the edge under it yet.
            var url = new Uri(new Uri(DeployedApps.Sales),
                $"api/v1/ProductView/Get?$top=6&$orderby=Name&e2e={Guid.NewGuid():N}&{AppResponseCacheAttribute.TenantQueryParameterName}={tenantId}");

            using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

            Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusOf(httpClient, url, accessToken: null),
                "An anonymous caller was answered under the url naming the store, which the edge keeps for its members.");

            using (var first = await Send(httpClient, url, accessToken))
            {
                first.EnsureSuccessStatusCode();
            }

            using var second = await Send(httpClient, url, accessToken);

            Assert.AreEqual("HIT", second.Headers.TryGetValues("cf-cache-status", out var cacheStatus) ? cacheStatus.Single() : null,
                $"The member's second request for the same url went to the origin ({string.Join(",", second.Headers.TryGetValues("App-Cache-Response", out var decision) ? decision : [])}).");
        }
        finally
        {
            await authManager.SignOut(CancellationToken.None);
        }
    }

    private async Task<HttpResponseMessage> Send(HttpClient httpClient, Uri url, string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        TestContext.WriteLine($"{url}: {(int)response.StatusCode} cf-cache-status={(response.Headers.TryGetValues("cf-cache-status", out var status) ? status.Single() : null)}");

        return response;
    }

    private async Task<HttpStatusCode> StatusOf(HttpClient httpClient, Uri url, string? accessToken)
    {
        using var response = await Send(httpClient, url, accessToken);

        return response.StatusCode;
    }
}
