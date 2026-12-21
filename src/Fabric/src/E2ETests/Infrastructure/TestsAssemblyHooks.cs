using System.Reflection;

namespace Bit.Fabric.E2ETests.Infrastructure;

[TestClass]
public static class TestsAssemblyHooks
{
    [GlobalTestInitialize]
    public static void EnsureMayRun(TestContext testContext) => TestSite.EnsureMayRun(CategoriesOf(testContext.FullyQualifiedTestClassName!, testContext.TestName!));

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

    /// <summary>A test's categories, its method's and its class's, as <c>--filter "TestCategory=..."</c> sees them.</summary>
    internal static IEnumerable<string> CategoriesOf(string testClassName, string testName)
    {
        var testClass = typeof(TestsAssemblyHooks).Assembly.GetType(testClassName, throwOnError: true)!;

        return testClass.GetMethods()
            .Where(method => method.Name == testName)
            .SelectMany(method => method.GetCustomAttributes<TestCategoryBaseAttribute>(inherit: true))
            .Concat(testClass.GetCustomAttributes<TestCategoryBaseAttribute>(inherit: true))
            .SelectMany(attribute => attribute.TestCategories);
    }
}
