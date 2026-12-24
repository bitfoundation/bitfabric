using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), Retry(2)]
public class SavingATeamAfterItsLogoTests : AppPageTest
{
    /// <summary>
    /// A logo is saved on its own while the form of the team is open: what the admin had typed there stays, and saves without
    /// a conflict, after an upload as after a removal.
    /// </summary>
    [TestMethod]
    public async Task ATeamSavesAfterItsLogoChanged()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // Signed in with a code, she needs no other one to save for the next minutes.
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, MagicLinkSignInUtils.NewTestEmail(), cancellationToken);

        await Page.GoToInApp(PageUrls.ManageMyTenants);
        await Page.WaitForBlazorInteractive();

        // In no team yet, so the section that creates one is open.
        var name = $"t{Guid.NewGuid():N}";
        await Page.GetByPlaceholder(AppStrings.EnterTenantName).First.FillEnsuringStable(name);
        await SaveAndWaitForRestart();

        await Page.GetByText(AppStrings.EditTenant, new() { Exact = true }).ClickAsync();

        var logo = Page.Locator($"img[src*='{AttachmentKind.TeamLogo}']");

        await Website().FillAsync("https://one.example.com");
        await Page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = TestImageFactory.Solid(TestImageFactory.Red, 256, 256) });
        await Expect(logo).ToBeVisibleAsync();
        await SaveAndWaitForRestart();
        Assert.AreEqual("https://one.example.com", await ReadWebsite());

        await Page.GetByText(AppStrings.EditTenant, new() { Exact = true }).ClickAsync();
        await Website().FillAsync("https://two.example.com");
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Remove, Exact = true }).ClickAsync();
        await Expect(logo).ToHaveCountAsync(0);
        await SaveAndWaitForRestart();
        Assert.AreEqual("https://two.example.com", await ReadWebsite());

        async Task<string?> ReadWebsite()
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.IgnoreQueryFilters().Where(tenant => tenant.Name == name).Select(tenant => tenant.WebsiteUrl).SingleAsync(cancellationToken);
        }
    }

    private ILocator Website() => Page.GetByLabel(AppStrings.TeamWebsite);

    /// <summary>
    /// The page restarts the app softly once the team is saved, which closes the section that was open: one opened before
    /// that would close too.
    /// </summary>
    private async Task SaveAndWaitForRestart()
    {
        var button = await SaveButton().ElementHandleAsync();
        await button.ClickAsync();
        await button.WaitForElementStateAsync(ElementState.Hidden);
    }

    /// <summary>The one of the section that is open.</summary>
    private ILocator SaveButton() => Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).Filter(new() { Visible = true }).First;
}
