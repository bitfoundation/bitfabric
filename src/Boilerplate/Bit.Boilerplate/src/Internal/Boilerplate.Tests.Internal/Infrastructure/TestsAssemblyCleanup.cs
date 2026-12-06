namespace Boilerplate.Tests.Internal.Infrastructure;

/// <summary>
/// The Windows apps' own data is put back here, <see cref="DeployedApiClientProvider"/>'s live MCP session and database
/// connections are closed, and the Aspire host the in-process tests (TemplateServer) started, if any, is stopped:
/// Boilerplate.Tests' own cleanup never runs for this assembly.
/// </summary>
[TestClass]
public partial class TestsAssemblyCleanup
{
    /// <summary>MSTest awaits a Task-returning cleanup, so nothing here blocks on a disposal.</summary>
    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        try
        {
            WindowsAppData.Restore();
        }
        finally
        {
            await DeployedApiClientProvider.ShutdownAsync();
            await Boilerplate.Tests.Infrastructure.TestsAssemblyInitializer.Cleanup();
        }
    }
}
