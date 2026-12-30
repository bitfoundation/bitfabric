using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), Retry(2)]
public class SavingATeamAfterItsLogoTests : AppPageTest
{
    /// <summary>
    /// The Edit of a team leads to its own App settings, where its logo, website and name are each saved on their own: what
    /// the admin had typed in one stays while another is saved, and then saves without a conflict.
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
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).Filter(new() { Visible = true }).First.ClickAsync();

        await Page.Locator(".tenant-card").Filter(new() { HasText = name }).GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.Edit}: {name}", Exact = true }).ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath.EndsWith(PageUrls.AppSettings, StringComparison.Ordinal));

        var logo = Page.Locator($"img[src*='{AttachmentKind.TeamLogo}']");

        await Website().FillEnsuringStable("https://one.example.com");
        await Page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = TestImageFactory.Solid(TestImageFactory.Red, 256, 256) });
        await Expect(logo).ToBeVisibleAsync();
        await Expect(Website()).ToHaveValueAsync("https://one.example.com");
        await Save(Website());
        Assert.AreEqual("https://one.example.com", (await Read()).WebsiteUrl);

        var title = Page.GetByPlaceholder(AppStrings.EnterTenantTitle);
        await title.FillAsync("A team with a title");
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Remove, Exact = true }).ClickAsync();
        await Expect(logo).ToHaveCountAsync(0);
        await Expect(title).ToHaveValueAsync("A team with a title");
        await Save(title);

        var team = await Read();
        Assert.AreEqual("A team with a title", team.Title);
        Assert.AreEqual("https://one.example.com", team.WebsiteUrl, "Saving the title leaves the website as it is stored.");
        Assert.IsNull(team.LogoId);

        async Task<Tenant> Read()
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(tenant => tenant.Name == name, cancellationToken);
        }
    }

    private ILocator Website() => Page.GetByLabel(AppStrings.TeamWebsite);

    /// <summary>Presses the Save of the field's own section and waits for the message that it was saved, then closes that.</summary>
    private async Task Save(ILocator field)
    {
        await Page.Locator("section.setting").Filter(new() { Has = field }).GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).ClickAsync();

        var saved = Page.GetByText(AppStrings.TenantSaved, new() { Exact = true });
        await Expect(saved.First).ToBeVisibleAsync();
        await Expect(saved).ToHaveCountAsync(0, new() { Timeout = 30_000 });
    }
}
