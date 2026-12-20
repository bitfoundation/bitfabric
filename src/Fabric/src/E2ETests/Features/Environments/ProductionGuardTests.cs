using Bit.Fabric.E2ETests.Features.HealthChecks;
using Bit.Fabric.E2ETests.Features.Smoke;

namespace Bit.Fabric.E2ETests.Features.Environments;

/// <summary>
/// Against Production the suite runs only the tests of the ReadOnly category, which neither sign in nor change data (See
/// TestSite.EnsureMayRun); against Test it runs every test.
/// </summary>
[TestClass, TestCategory(TestCategories.Unit)]
public partial class ProductionGuardTests
{
    [TestMethod]
    public void ProductionsSettings_Should_LetOnlyTheReadOnlyTestsThrough()
    {
        var production = Settings("appsettings.Production.json");

        Assert.IsTrue(TestSite.NamesProduction(production));

        TestSite.EnsureMayRun(production, [TestCategories.Api, TestCategories.ReadOnly]);
        TestSite.EnsureMayRun(production, [TestCategories.Web, TestCategories.ReadOnly]);
        TestSite.EnsureMayRun(production, [TestCategories.Unit]);

        foreach (var categories in (string[][])[[TestCategories.Web], [TestCategories.Api], [TestCategories.Windows], [TestCategories.Android], []])
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => TestSite.EnsureMayRun(production, categories), $"[{string.Join(", ", categories)}]");
        }
    }

    [TestMethod]
    public void TestsSettings_Should_LetEveryTestThrough()
    {
        var test = Settings();

        Assert.IsFalse(TestSite.NamesProduction(test));

        foreach (var category in (string[])[TestCategories.Web, TestCategories.Api, TestCategories.Windows, TestCategories.Android])
        {
            TestSite.EnsureMayRun(test, [category]);
        }
    }

    /// <summary>One of Production's addresses, its app id or its environment among Test's settings makes the run Production's.</summary>
    [TestMethod]
    [DataRow("TestSite:WebApp", "https://app.bitfabric.co/")]
    [DataRow("TestSite:Api", "https://api.bitfabric.co/")]
    [DataRow("TestSite:LandingPage", "https://bitfabric.co/")]
    [DataRow("TestSite:LandingPage", "https://www.bitfabric.co/")]
    [DataRow("TestSite:WindowsUpdateFeed", "https://windows.bitfabric.co/")]
    [DataRow("TestSite:AppId", "co.bitfabric.app")]
    [DataRow("TestSite:Environment", "Production")]
    public void AnyOfProductionsValues_Should_StopATestThatIsNotReadOnly(string key, string value)
    {
        var settings = Settings(overrides: new() { [key] = value });

        Assert.ThrowsExactly<InvalidOperationException>(() => TestSite.EnsureMayRun(settings, [TestCategories.Web]));

        TestSite.EnsureMayRun(settings, [TestCategories.Web, TestCategories.ReadOnly]);
    }

    /// <summary>The guard reads a category off the method, off its class, and off the class running a method it inherits.</summary>
    [TestMethod]
    public void TheGuard_Should_ReadATestsCategoriesWhereverTheyAre()
    {
        Assert.Contains(TestCategories.ReadOnly, Categories<HealthCheckTests>(nameof(HealthCheckTests.TheBareStatus_Should_BeHealthyForAnyone)));
        Assert.DoesNotContain(TestCategories.ReadOnly, Categories<HealthCheckTests>(nameof(HealthCheckTests.TheDetailedReport_Should_ShowEveryCheckHealthyOrNotConfigured)));
        Assert.Contains(TestCategories.ReadOnly, Categories<WebSmokeTests>(nameof(WebSmokeTests.App_Should_BecomeInteractive)));
        Assert.DoesNotContain(TestCategories.ReadOnly, Categories<WindowsSmokeTests>(nameof(WindowsSmokeTests.App_Should_BecomeInteractive)));
    }

    private static string[] Categories<TTestClass>(string testName) => [.. TestsAssemblyHooks.CategoriesOf(typeof(TTestClass).FullName!, testName)];

    /// <summary>The files alone, without this machine's environment variables or user secrets.</summary>
    private static IConfiguration Settings(string? environmentFile = null, Dictionary<string, string?>? overrides = null)
    {
        var builder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false);

        if (environmentFile is not null)
        {
            builder.AddJsonFile(environmentFile, optional: false);
        }

        return builder.AddInMemoryCollection(overrides).Build();
    }
}
