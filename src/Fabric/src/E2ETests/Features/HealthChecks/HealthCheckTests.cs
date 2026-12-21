using Bit.Fabric.Shared.Features.Diagnostic;

namespace Bit.Fabric.E2ETests.Features.HealthChecks;

/// <summary>
/// MapAppHealthChecks on the web app and the api: /health runs every check, /alive only the "live" ones, and both answer
/// anyone with the bare status, as the landing page's /health does. The names and details are /bitfabric/v1/health's, which only a session with
/// Operations_View reads.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class HealthCheckTests
{
    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(2) };

    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory(TestCategories.ReadOnly)]
    [DataRow("WebApp", "health")]
    [DataRow("WebApp", "alive")]
    [DataRow("Api", "health")]
    [DataRow("Api", "alive")]
    [DataRow("LandingPage", "health")]
    public async Task TheBareStatus_Should_BeHealthyForAnyone(string host, string path)
    {
        var address = new Uri(host switch { "Api" => TestSite.Api, "LandingPage" => TestSite.LandingPage, _ => TestSite.WebApp }, path);

        using var response = await httpClient.GetAsync(address, TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{address}: {body}");
        Assert.AreEqual("Healthy", body, $"{address} answered '{body}'.");
    }

    [TestMethod]
    [DataRow("WebApp")]
    [DataRow("Api")]
    public async Task TheDetailedReport_Should_ShowEveryCheckHealthyOrNotConfigured(string host)
    {
        var globalAdmin = await TestSiteAccounts.GlobalAdmin();
        var address = new Uri(host is "Api" ? TestSite.Api : TestSite.WebApp, "bitfabric/v1/health");

        using var response = await globalAdmin.Client.HttpClient.GetAsync(address, TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.IsTrue(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable, $"{address} answered {(int)response.StatusCode}: {body}");

        var report = JsonSerializer.Deserialize<HealthReportDto>(body, JsonSerializerOptions.Web);

        Assert.IsNotNull(report, $"{address} returned no report.");
        Assert.IsNotEmpty(report.Entries, $"{address} answered {(int)response.StatusCode} with no checks.");

        var failures = report.Entries
            .Where(entry => entry.Value.Status is not HealthCheckStatus.Healthy
                && (entry.Value.Status is not HealthCheckStatus.Degraded || entry.Value.IsNotConfigured is false))
            .Select(entry => $"'{entry.Key}' is {entry.Value.Status}: {entry.Value.Description}")
            .ToArray();

        Assert.IsEmpty(failures, $"{address}:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }
}
