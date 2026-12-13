namespace Bit.Fabric.E2ETests.Infrastructure.Services;

/// <summary>
/// Turns the deployment into a live page: the web opener navigates the test's own page, the hybrid ones launch the
/// installed app and attach over CDP. Null means no app on that platform, which <see cref="AppTestBase.OpenApp"/>
/// reports as skipped rather than failed.
/// </summary>
public interface IAppOpener
{
    Task<IPage?> TryOpen(AppTestBase test);
}

public sealed class WebAppOpener : IAppOpener
{
    public async Task<IPage?> TryOpen(AppTestBase test)
    {
        await test.Page.GotoAsync(TestSite.WebApp.ToString());

        return test.Page;
    }
}

public sealed class WindowsAppOpener : IAppOpener
{
    public async Task<IPage?> TryOpen(AppTestBase test)
    {
        var (page, stop) = await test.Playwright.LaunchWindowsApp();

        test.RegisterForCleanup(stop);

        return page;
    }
}

/// <summary>Opens nothing while <see cref="TestSite.AndroidAppId"/> is off, which skips every Android test.</summary>
public sealed class AndroidAppOpener : IAppOpener
{
    public async Task<IPage?> TryOpen(AppTestBase test)
    {
        if (TestSite.AndroidAppId is not { } applicationId)
            return null;

        var (page, stop) = await test.Playwright.LaunchAndroidApp(applicationId);

        test.RegisterForCleanup(stop);

        return page;
    }
}
