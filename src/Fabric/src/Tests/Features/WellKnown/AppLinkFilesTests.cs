namespace Bit.Fabric.Tests.Features.WellKnown;

/// <summary>
/// The app link files in Client.Web's wwwroot/.well-known are what each deployment starts from: cd-fabric keeps only the
/// apps of its environment's APP_ID and adds the fingerprint of the key that environment's Android app is signed with.
/// An app of another publisher named here, such as the template's sample apps a template upgrade brings back, could
/// open bitfabric.co's links, and with get_login_creds use its passkeys.
/// </summary>
[TestClass]
public class AppLinkFilesTests
{
    /// <summary>Every APP_ID cd-fabric builds bit Fabric's native apps with is under it.</summary>
    private const string bitFabricsAppIds = "co.bitfabric.";

    [TestMethod, TestCategory("FastTest")]
    public void AppLinkFiles_Should_NameOnlyBitFabricsOwnApps()
    {
        var wellKnown = Path.Combine(FindSrcDirectory(), "Client", "Bit.Fabric.Client.Web", "wwwroot", ".well-known");

        using var assetLinks = JsonDocument.Parse(File.ReadAllText(Path.Combine(wellKnown, "assetlinks.json")));

        var packages = assetLinks.RootElement.EnumerateArray()
            .Select(statement => statement.GetProperty("target").TryGetProperty("package_name", out var package) ? package.GetString()! : null)
            .OfType<string>();

        using var association = JsonDocument.Parse(File.ReadAllText(Path.Combine(wellKnown, "apple-app-site-association.json")));

        // An iOS app id is the Apple team id, then the bundle id.
        var bundleIds = association.RootElement.EnumerateObject()
            .SelectMany(section => section.Value.TryGetProperty("apps", out var apps) ? apps.EnumerateArray().Select(app => app.GetString()!) : [])
            .Concat(association.RootElement.GetProperty("applinks").GetProperty("details").EnumerateArray().Select(detail => detail.GetProperty("appID").GetString()!))
            .Select(appId => appId.Split('.', 2).ElementAtOrDefault(1) ?? appId);

        var others = packages.Concat(bundleIds).Where(appId => appId.StartsWith(bitFabricsAppIds, StringComparison.Ordinal) is false).Distinct().ToArray();

        Assert.IsEmpty(others, $"bit Fabric's app link files let apps that aren't bit Fabric's open its links: {string.Join(", ", others)}.");
    }

    private static string FindSrcDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "Client", "Bit.Fabric.Client.Web", "wwwroot", ".well-known")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException($"No src directory with Client.Web's wwwroot/.well-known was found above {AppContext.BaseDirectory}.");
    }
}
