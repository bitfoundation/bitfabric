using Bit.Fabric.Tests.Features.Identity;
using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), Retry(2)]
public class ARenamedTeamTests : AppPageTest
{
    [TestMethod]
    public async Task ARenamedTeam_Should_HaveItsNewNameInTheAccountMenu_AtOnce()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, MagicLinkSignInUtils.NewTestEmail(), TestContext.CancellationToken);
        await Page.GoToInApp(PageUrls.ManageMyTenants);
        await Page.WaitForBlazorInteractive();

        var name = $"t{Guid.NewGuid():N}";
        await Page.GetByPlaceholder(AppStrings.EnterTenantName).First.FillEnsuringStable(name);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).Filter(new() { Visible = true }).First.ClickAsync();
        await Page.Locator(".tenant-card").Filter(new() { HasText = name }).GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.Edit}: {name}", Exact = true }).ClickAsync();
        await Expect(AppShellPage.CurrentTenant(Page)).ToHaveTextAsync(name);

        var title = Page.GetByPlaceholder(AppStrings.EnterTenantTitle);
        await title.FillEnsuringStable("Renamed team");
        await Page.Locator("section.setting").Filter(new() { Has = title }).GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.TenantSaved, new() { Exact = true }).First).ToBeVisibleAsync();

        await Expect(AppShellPage.CurrentTenant(Page)).ToHaveTextAsync("Renamed team");
    }
}
