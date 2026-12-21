namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// What a test drives, so a run can target one of them, e.g. <c>dotnet test --filter "TestCategory=Web"</c>
/// (See RunTests.bat).
/// </summary>
public static class TestCategories
{
    /// <summary>Tests of the deployed web app in a browser.</summary>
    public const string Web = "Web";

    /// <summary>
    /// Tests driving the installed apps' WebView over CDP (See <see cref="Microsoft.Playwright.IPlaywrightExtensions"/>).
    /// The Android ones are skipped while no Android app is published for the deployment (See <see cref="TestSite.AndroidAppId"/>).
    /// </summary>
    public const string Windows = "Windows";
    public const string Android = "Android";

    /// <summary>Browserless tests calling the deployment over http, its <c>/dev-mcp</c> included.</summary>
    public const string Api = "Api";

    /// <summary>Tests of the suite's own infrastructure, on this machine alone: they never reach the deployment.</summary>
    public const string Unit = "Unit";

    /// <summary>
    /// Tests that neither sign in nor change data, beside the platform category they run on: the only ones a run against
    /// Production runs (See <see cref="TestSite.EnsureMayRun(IEnumerable{string})"/>).
    /// </summary>
    public const string ReadOnly = "ReadOnly";
}
