namespace Bit.Fabric.E2ETests.Features.AppUpdate;

/// <summary>
/// Self-update only ever runs on a user's machine: WindowsAppUpdateService points a Velopack UpdateManager at the
/// deployment's feed, and Velopack's installer, Update.exe and package folder do the rest. This checks the two halves that
/// make an update possible, against this machine's installation and the live feed: the app is laid out the way its setup
/// leaves it, and the feed still serves a downloadable full release, no older than what is installed. Applying an update
/// is not driven here: it replaces the machine's installation, and Velopack restarts the app to finish.
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WindowsAppUpdateFeedTests
{
    private const string releasesFile = "releases.win.json";

    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(1) };

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheInstalledApp_Should_BeAbleToUpdateItselfFromItsFeed()
    {
        var installed = InstalledVersion();

        var fullReleases = (await ReadFeed()).Where(asset => asset.Type is "Full").ToArray();

        Assert.IsNotEmpty(fullReleases, $"{TestSite.WindowsUpdateFeed}{releasesFile} lists no full release of {TestSite.AppId}, so a machine more than one release behind can't update.");

        var newest = fullReleases.MaxBy(asset => asset.Version)!;

        Assert.IsGreaterThanOrEqualTo(installed, newest.Version,
            $"{TestSite.AppId} {installed} is installed while its feed offers nothing newer than {newest.Version}: every installed copy is stranded ahead of it.");

        await AssertIsDownloadable(newest);
    }

    /// <summary>
    /// The shim's current build, the Update.exe Velopack re-launches the app through, and the package folder it stages a
    /// download in. An app copied into place rather than installed has neither of the last two.
    /// </summary>
    private static Version InstalledVersion()
    {
        var root = WindowsAppData.InstallFolder;

        if (Directory.Exists(root) is false)
            Assert.Inconclusive($"{TestSite.AppId} is not installed on this machine (See {TestSite.WindowsUpdateFeed}{TestSite.AppId}-win-Setup.exe).");

        Assert.IsTrue(File.Exists(Path.Combine(root, "Update.exe")), $"{root} has no Update.exe, so the app can't update itself.");
        Assert.IsTrue(Directory.Exists(Path.Combine(root, "packages")), $"{root} has no packages folder, where an update is downloaded before it is applied.");
        Assert.IsTrue(File.Exists(WindowsAppData.InstalledExecutable), $"{root} holds no current build of the app.");

        var declared = FileVersionInfo.GetVersionInfo(WindowsAppData.InstalledExecutable).FileVersion;

        Assert.IsTrue(Version.TryParse(declared, out var parsed), $"{WindowsAppData.InstalledExecutable} declares '{declared}', which is no version.");

        return new Version(parsed!.Major, parsed.Minor, parsed.Build);
    }

    private async Task<(string Type, Version Version, string FileName, long Size)[]> ReadFeed()
    {
        var address = $"{TestSite.WindowsUpdateFeed}{releasesFile}";

        using var response = await httpClient.GetAsync(address, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{address} answered {(int)response.StatusCode}, and it is what every installed app reads to update.");

        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        var assets = JsonNode.Parse(body)?["Assets"]?.AsArray()
            ?? throw new AssertFailedException($"{address} is not a Velopack release feed: {body[..Math.Min(400, body.Length)]}");

        var mine = assets.Where(asset => asset!["PackageId"]!.GetValue<string>() == TestSite.AppId)
            .Select(asset => (
                Type: asset!["Type"]!.GetValue<string>(),
                Version: ReleaseVersion(asset["Version"]!.GetValue<string>()),
                FileName: asset["FileName"]!.GetValue<string>(),
                Size: asset["Size"]!.GetValue<long>()))
            .ToArray();

        Assert.IsNotEmpty(mine, $"{address} lists no release of {TestSite.AppId}.");

        return mine;
    }

    /// <summary>A Test build is versioned like 1.0.20-build.53: its release, then which build of it.</summary>
    private static Version ReleaseVersion(string version)
    {
        var match = SemanticVersion().Match(version);

        Assert.IsTrue(match.Success, $"The feed lists version '{version}', which vpk can't have packed.");

        return new Version(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                           int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
                           int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>A ranged request: what is in question is whether the file is there, at the size the feed says.</summary>
    private async Task AssertIsDownloadable((string Type, Version Version, string FileName, long Size) asset)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{TestSite.WindowsUpdateFeed}{asset.FileName}");
        request.Headers.Range = new(0, 1023);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        Assert.IsTrue(response.IsSuccessStatusCode, $"{asset.FileName} answered {(int)response.StatusCode}, so the release the feed offers can't be downloaded.");

        var served = response.Content.Headers.ContentRange?.Length ?? response.Content.Headers.ContentLength;

        Assert.AreEqual(asset.Size, served, $"{asset.FileName} is {served} bytes where the feed says {asset.Size}, and Velopack refuses a download that doesn't match.");
    }

    [GeneratedRegex(@"^(\d+)\.(\d+)\.(\d+)")]
    private static partial Regex SemanticVersion();
}
