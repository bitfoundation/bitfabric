using Boilerplate.Tests.Features.Identity;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), Retry(2)]
public class AMemberSeesTheirOwnTenantOnAnyAddressTests : AppPageTest
{
    private const string primaryColor = "getComputedStyle(document.documentElement).getPropertyValue('--bit-clr-pri').trim().toLowerCase()";

    /// <summary>
    /// A tenant's address shows its visitors that tenant. Someone who belongs to another one and signs in there sees their
    /// own instead, at once and when they come back: its brand on the page, and its data in what the app asks the server.
    /// </summary>
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task AMemberSeesTheirOwnTenantOnAnyAddress(string blazorMode)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = blazorMode;
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var summit = new Uri($"http://summit.dev.localhost:{server.WebAppAddress.Port}/");
        var summitsColor = TenantAccentStyle.CreateTheme("#c2541d", AppThemePresets.LightBackground, isDark: false).Color.Primary.Main!.ToLowerInvariant();
        var diagnosticPage = new Uri(summit, PageUrls.Diagnostic).ToString();

        // ---- A visitor ----
        await Page.GotoAsync(diagnosticPage);
        await DiagnosticPageTenantUtils.AssertTenant(Page, TenantConfiguration.SummitTenantId);
        await Page.WaitForFunctionAsync($"color => {primaryColor} === color", summitsColor);

        // ---- A member of Willow signs in there, with no reload ----
        await Page.GotoAsync(new Uri(summit, PageUrls.SignIn).ToString());
        await SignInPanelUtils.SubmitCredentials(Page, "willow-user@bitfabric.co", TestData.DefaultTestPassword);
        await Expect(Page).ToHaveURLAsync(summit.ToString());

        await Page.GoToInApp(PageUrls.Diagnostic);
        await AssertWillow();

        // ---- And comes back later ----
        await Page.GotoAsync(diagnosticPage);
        await AssertWillow();

        async Task AssertWillow()
        {
            await DiagnosticPageTenantUtils.AssertTenant(Page, TenantConfiguration.FallbackTenantId);
            await Page.WaitForFunctionAsync($"color => {primaryColor} !== color", summitsColor);
        }
    }
}
