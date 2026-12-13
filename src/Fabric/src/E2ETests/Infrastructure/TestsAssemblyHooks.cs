namespace Bit.Fabric.E2ETests.Infrastructure;

[TestClass]
public static class TestsAssemblyHooks
{
    [AssemblyInitialize]
    public static void Initialize(TestContext _) => TestSite.EnsureNotProduction();

    /// <summary>
    /// The machine's own Windows app data goes back, and the global admin's session is signed out: Bit.Fabric.Tests'
    /// own hooks never run for this assembly.
    /// </summary>
    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        try
        {
            WindowsAppData.Restore();
        }
        finally
        {
            await TestSiteAccounts.DisposeAsync();
        }
    }
}
