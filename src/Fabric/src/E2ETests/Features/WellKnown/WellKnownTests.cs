namespace Bit.Fabric.E2ETests.Features.WellKnown;

/// <summary>
/// The app links Client.Web's wwwroot/.well-known publishes: assetlinks.json (Android App Links) and
/// apple-app-site-association (iOS universal links and Handoff). They tell a phone which installed apps may open this
/// site's links, so they name bit Fabric's own apps and nobody else's.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WellKnownTests
{
    /// <summary>Every APP_ID cd-fabric.yml builds bit Fabric's native apps with is under it.</summary>
    private const string bitFabricsAppIds = "co.bitfabric.";

    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(1) };

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AssetLinks_Should_NameOnlyBitFabricsOwnApps()
    {
        using var document = await GetJson("assetlinks.json");

        var packages = document.RootElement.EnumerateArray()
            .Select(statement => statement.GetProperty("target").GetProperty("package_name").GetString()!)
            .ToArray();

        var others = packages.Where(package => package.StartsWith(bitFabricsAppIds, StringComparison.Ordinal) is false).ToArray();

        Assert.IsEmpty(others, $"assetlinks.json lets apps that aren't bit Fabric's open its links: {string.Join(", ", others)}.");
    }

    [TestMethod]
    public async Task AppleAppSiteAssociation_Should_NameOnlyBitFabricsOwnApps()
    {
        using var document = await GetJson("apple-app-site-association");

        // An iOS app id is the Apple team id, then the bundle id.
        var appIds = document.RootElement.EnumerateObject()
            .SelectMany(section => section.Value.TryGetProperty("apps", out var apps) ? apps.EnumerateArray().Select(app => app.GetString()!) : [])
            .Concat(document.RootElement.GetProperty("applinks").GetProperty("details").EnumerateArray()
                .SelectMany(detail => detail.TryGetProperty("appIDs", out var ids) ? ids.EnumerateArray().Select(id => id.GetString()!) : [detail.GetProperty("appID").GetString()!]))
            .ToArray();

        var others = appIds.Where(appId => appId.Split('.', 2).ElementAtOrDefault(1)?.StartsWith(bitFabricsAppIds, StringComparison.Ordinal) is not true).ToArray();

        Assert.IsEmpty(others, $"apple-app-site-association lets apps that aren't bit Fabric's open its links: {string.Join(", ", others)}.");
    }

    /// <summary>Once the deployment's Android app is published (See appsettings.json), its links open in it.</summary>
    [TestMethod]
    public async Task AssetLinks_Should_LetTheDeploymentsAndroidAppOpenItsLinks()
    {
        if (TestSite.AndroidAppId is not { } package)
        {
            Assert.Inconclusive("The deployment has no Android app yet (See appsettings.json).");
            return;
        }

        using var document = await GetJson("assetlinks.json");

        var statement = document.RootElement.EnumerateArray().SingleOrDefault(s => s.GetProperty("target").GetProperty("package_name").GetString() == package);

        Assert.AreNotEqual(JsonValueKind.Undefined, statement.ValueKind, $"assetlinks.json does not name {package}.");
        Assert.Contains("delegate_permission/common.handle_all_urls", statement.GetProperty("relation").EnumerateArray().Select(r => r.GetString()).ToArray());
        Assert.IsGreaterThan(0, statement.GetProperty("target").GetProperty("sha256_cert_fingerprints").GetArrayLength(), $"{package} has no certificate fingerprint.");
    }

    private async Task<JsonDocument> GetJson(string file)
    {
        var address = TestSite.Page($".well-known/{file}");

        using var response = await httpClient.GetAsync(address, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{address} answered {(int)response.StatusCode}.");
        Assert.IsNotNull(response.Content.Headers.ContentType, $"{address} is served with no Content-Type.");
        Assert.AreEqual("application/json", response.Content.Headers.ContentType.MediaType, $"{address} is served as {response.Content.Headers.ContentType}.");

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }
}
