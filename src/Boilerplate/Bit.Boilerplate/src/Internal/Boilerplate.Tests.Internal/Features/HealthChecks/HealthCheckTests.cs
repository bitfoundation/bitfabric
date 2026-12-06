using System.Net.Http.Json;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Internal.Features.HealthChecks;

/// <summary>
/// MapAppHealthChecks (Server.Shared) on every deployment: /health runs every check, /alive only the "live" ones, and
/// both answer with the bare status - the names and details stay behind /bitfabric/v1/health and the Dev MCP's GetHealth, which
/// are both global-admin only.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class HealthCheckTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(DeployedApps.AdminPanelApi, DeployedApps.AdminPanel, DisplayName = "AdminPanelApi and AdminPanel")]
    [DataRow(DeployedApps.TodoApi, DeployedApps.Todo, DisplayName = "TodoApi and Todo")]
    [DataRow(DeployedApps.Sales, null, DisplayName = "Sales (integrated API)")]
    public async Task DetailedReport_Should_ShowEveryCheckHealthyOrNotConfigured(string api, string? webApp)
    {
        DeployedApiClientProvider.SkipWithoutGlobalAdminCredentials();

        await using var ownApiClient = api is DeployedApps.AdminPanelApi
            ? null
            : await DeployedApiClientProvider.SignInGlobalAdminOn(api, TestContext.CancellationToken);

        var apiClient = ownApiClient ?? await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);

        try
        {
            string[] hosts = webApp is null ? [api] : [api, webApp];
            List<string> failures = [];

            foreach (var host in hosts)
            {
                using HttpRequestMessage request = new(HttpMethod.Get, new Uri(new Uri(host), "bitfabric/v1/health"));
                request.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), [HttpStatusCode.ServiceUnavailable]);

                using var response = await apiClient.HttpClient.SendAsync(request, TestContext.CancellationToken);
                var report = await response.Content.ReadFromJsonAsync<HealthReportDto>(JsonSerializerOptions.Web, TestContext.CancellationToken);

                Assert.IsNotNull(report, $"{host}bitfabric/v1/health returned no report.");
                Assert.Contains("binStorage", report.Entries.Keys, $"{host}bitfabric/v1/health answered {(int)response.StatusCode} without the checks a report has.");

                failures.AddRange(report.Entries
                    .Where(entry => entry.Value.Status is not HealthCheckStatus.Healthy
                        && (entry.Value.Status is not HealthCheckStatus.Degraded || entry.Value.IsNotConfigured is false))
                    .Select(entry => $"{host}bitfabric/v1/health '{entry.Key}' is {entry.Value.Status}: {entry.Value.Description}"));
            }

            Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
        }
        finally
        {
            if (ownApiClient is not null)
                await ownApiClient.Services.GetRequiredService<AuthManager>().SignOut(CancellationToken.None);
        }
    }
}
