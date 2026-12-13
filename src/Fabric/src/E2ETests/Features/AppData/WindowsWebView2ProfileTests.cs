using System.Net.Http.Json;

namespace Bit.Fabric.E2ETests.Features.AppData;

/// <summary>
/// The Test app keeps its WebView2 profile under its environment's name, apart from the Production app's on the same
/// machine. The template's suite launches only Production builds, so a build that ignored the environment would pass
/// there and is caught here.
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsWebView2ProfileTests : AppTestBase
{
    /// <summary>The pull request that names the profile after the environment: builds before it use WebView2's default.</summary>
    private const int ProfilePerEnvironmentPullRequest = 570;

    protected override IAppOpener AppOpener => new WindowsAppOpener();

    [TestMethod]
    public async Task TheTestApp_Should_KeepItsWebView2ProfileUnderItsEnvironmentsName()
    {
        await OpenApp();

        var expected = WindowsAppData.WebView2UserDataFolder;
        var used = IPlaywrightExtensions.WindowsAppWebView2UserDataFolder();

        Assert.IsNotNull(used, $"No WebView2 process of the app names its user data folder (--user-data-dir) next to --remote-debugging-port={IPlaywrightExtensions.WindowsCdpPort}.");

        if (string.Equals(Path.GetFullPath(used), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase))
        {
            Assert.IsTrue(Directory.Exists(expected), $"WebView2 runs with {expected}, which doesn't exist.");
            return;
        }

        var productVersion = FileVersionInfo.GetVersionInfo(WindowsAppData.InstalledExecutable).ProductVersion ?? "";

        if (await HasProfilePerEnvironment(productVersion) is false)
            Assert.Inconclusive($"The installed Test app, {productVersion}, is from before #{ProfilePerEnvironmentPullRequest} and keeps WebView2's profile at {used}. Once Test ships #{ProfilePerEnvironmentPullRequest}, it must be {expected}.");

        Assert.Fail($"The installed Test app, {productVersion}, has #{ProfilePerEnvironmentPullRequest} but runs WebView2 with {used} instead of {expected}.");
    }

    /// <summary>
    /// Whether the commit the installed build names in its product version has the pull request's merge commit, as
    /// GitHub compares them. Inconclusive when GitHub can't tell.
    /// </summary>
    private async Task<bool> HasProfilePerEnvironment(string productVersion)
    {
        if (productVersion.Split('+') is not [_, var commit])
            throw new AssertInconclusiveException($"The installed Test app's product version, '{productVersion}', names no commit, so whether it has #{ProfilePerEnvironmentPullRequest} is unknown.");

        using var gitHub = new HttpClient { BaseAddress = new("https://api.github.com/repos/bitfoundation/bitfabric/") };
        gitHub.DefaultRequestHeaders.UserAgent.ParseAdd("bit-fabric-e2e-tests");

        try
        {
            var pullRequest = await gitHub.GetFromJsonAsync<JsonNode>($"pulls/{ProfilePerEnvironmentPullRequest}", TestContext.CancellationToken);

            if (pullRequest?["merge_commit_sha"]?.GetValue<string>() is not { } mergeCommit || pullRequest["merged"]?.GetValue<bool>() is not true)
                return false;

            var comparison = await gitHub.GetFromJsonAsync<JsonNode>($"compare/{mergeCommit}...{commit}", TestContext.CancellationToken);

            return comparison?["status"]?.GetValue<string>() is "ahead" or "identical";
        }
        catch (HttpRequestException exp)
        {
            throw new AssertInconclusiveException($"GitHub couldn't tell whether the installed Test app's commit {commit} has #{ProfilePerEnvironmentPullRequest}: {exp.Message}", exp);
        }
    }
}
