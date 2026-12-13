namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>
/// The accounts of this project's user secrets sign in on the Test site. RunTests.bat runs these first and nothing
/// else when one fails: the stored password no longer matches, and every test signing in with it would lock the live
/// account out. A secret that is missing skips them instead, with the tests that need it.
/// </summary>
[TestClass, TestCategory(TestCategories.Api)]
public partial class TestSiteAccountsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheMember_Should_SignInWithItsPassword()
    {
        await TestSiteAccounts.Member();
    }

    [TestMethod]
    public async Task TheGlobalAdmin_Should_BeAskedForItsSecondFactor()
    {
        await TestSiteAccounts.GlobalAdminPassword();
    }

    [TestMethod]
    public async Task TheGlobalAdmin_Should_OpenDevMcpWithItsAuthenticatorCode()
    {
        var globalAdmin = await TestSiteAccounts.GlobalAdmin();

        var info = await globalAdmin.Mcp.GetDeploymentInfo(TestContext.CancellationToken);

        var environment = info["instance"]?["environmentName"]?.GetValue<string>();

        Assert.IsNotNull(environment, $"/dev-mcp of {TestSite.Api} names no environment: {info}");
        Assert.AreEqual(TestSite.Environment, environment, $"/dev-mcp of {TestSite.Api} reports another environment: {info["instance"]}");
    }
}
