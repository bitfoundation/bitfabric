namespace Bit.Fabric.E2ETests.Features.SecurityHeaders;

/// <summary>
/// The app-wide Content-Security-Policy (Client.Core's ContentSecurityPolicy.razor) in a real browser: every origin the
/// deployed app loads from must be in it, or the browser blocks it - silently, from the user's point of view.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebContentSecurityPolicyTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task App_Should_BootWithoutAnyCspViolation()
    {
        // Enforced ones only: Cloudflare's script monitoring adds a report-only policy to a sample of the responses,
        // which reports every script and connection of the page without blocking any of them.
        await Page.AddInitScriptAsync("""
            window.__cspViolations = [];
            document.addEventListener('securitypolicyviolation', e => e.disposition === 'enforce' && window.__cspViolations.push(`${e.effectiveDirective} blocked ${e.blockedURI} (${e.sourceFile}:${e.lineNumber})`));
            """);

        var page = await OpenApp();
        await WaitUntilInteractive(page);
        await ReloadOnWebAssembly(page);

        await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = (float)TimeSpan.FromMinutes(1).TotalMilliseconds });

        var violations = await page.EvaluateAsync<string[]>("window.__cspViolations");
        Assert.IsEmpty(violations, string.Join(Environment.NewLine, violations));
    }
}
