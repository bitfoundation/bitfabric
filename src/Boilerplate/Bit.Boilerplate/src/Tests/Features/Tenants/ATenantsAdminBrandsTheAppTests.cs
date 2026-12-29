//+:cnd:noEmit
using Boilerplate.Tests.Features.Identity;
using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), Retry(2)]
public class ATenantsAdminBrandsTheAppTests : AppPageTest
{
    /// <summary>Dark enough for every design system to show it as it is: Glass darkens a lighter one until it reads as text.</summary>
    private const string tenantColor = "#8a2255";

    /// <summary>
    /// From the list of their tenants, the admin edits one they aren't in: the app enters it and opens its own settings. They pick
    /// a color and, before saving it, upload the tenant's logo, which is saved on its own: the app wears the logo at once and
    /// still saves the color, both without a restart, and after a reload. Both can be taken away again.
    /// </summary>
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task ATenantsAdminBrandsTheApp(string blazorMode)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = blazorMode;
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            //#if (signalR == true)
            configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";
            //#endif
        }).Start(cancellationToken);

        // Signed in with a code, she needs no other one to save for the next minutes.
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, MagicLinkSignInUtils.NewTestEmail(), cancellationToken);

        await Page.GoToInApp(PageUrls.ManageMyTenants);
        await Page.WaitForBlazorInteractive();

        // In no tenant yet, so the section that creates one is open. A domain says what it takes as it is typed, before anything is saved.
        var domainWarning = Page.GetByText(AppStrings.TenantDomainLimitTitle);
        await Page.GetByLabel(AppStrings.Domain, new() { Exact = true }).FillEnsuringStable("shop.example");
        await Expect(domainWarning).ToBeVisibleAsync();
        await Page.GetByLabel(AppStrings.Domain, new() { Exact = true }).FillEnsuringStable("");
        await Expect(domainWarning).ToBeHiddenAsync();

        var tenantName = $"t{Guid.NewGuid():N}";
        await CreateTenant(tenantName);
        await Page.GetByText(AppStrings.CreateNewTenant, new() { Exact = true }).ClickAsync();
        await CreateTenant($"t{Guid.NewGuid():N}");

        // In the second one now, and the first has nothing of its own yet.
        await Page.Locator(".tenant-card").Filter(new() { HasText = tenantName }).GetByRole(AriaRole.Button, new() { Name = AppStrings.Edit, Exact = true }).ClickAsync();
        await Expect(Page.GetByText(string.Format(AppStrings.AppSettingsOfTenantSubtitle, tenantName)).First).ToBeVisibleAsync();

        var color = Setting(AppStrings.TenantAccentColorHint);

        // ---- The color, not saved yet, then the logo ----
        await Page.GetByRole(AriaRole.Textbox, new() { Name = "Hex" }).FillEnsuringStable(tenantColor.ToUpperInvariant());
        await Page.Keyboard.PressAsync("Tab");

        await Page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = TestImageFactory.Solid(TestImageFactory.Red, 256, 256) });

        // The form's own picture of it, and the app's.
        var logos = Page.Locator($"img[src*='{AttachmentKind.TenantLogo}']").Filter(new() { Visible = true });
        await Expect(logos).Not.ToHaveCountAsync(0);
        await Expect(logos.Nth(1)).ToBeVisibleAsync();

        Assert.AreNotEqual(tenantColor, await PrimaryColor(), "The color shows before it is saved.");

        await SaveButton(color).ClickAsync();
        await WaitForPrimaryColor(tenantColor);

        // ---- After a reload: from its first paint, where prerendering knows who is signed in (See RequestHeadersDelegatingHandler) ----
        if (blazorMode is nameof(BlazorWebAppMode.BlazorWebAssembly))
        {
            var html = await (await Page.APIRequest.GetAsync(Page.Url)).TextAsync();
            Assert.Contains($"--bit-clr-pri:{tenantColor}", html.ToLowerInvariant(), "The prerendered page has the app's own color.");
            Assert.Contains(nameof(AttachmentKind.TenantLogo), html);
        }

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();
        await WaitForPrimaryColor(tenantColor);

        // ---- The menu's accent colors start with the tenant's, and a blue is beside it ----
        var swatches = Page.Locator(".app-menu-callout .accent-color-switcher").GetByRole(AriaRole.Button);
        await AppMenuUtils.ClickItem(Page, _ => swatches.Nth(1));
        // Each design system makes its own shade of the blue.
        await Page.WaitForFunctionAsync($"() => {{ const [, red, green, blue] = /^#(..)(..)(..)$/.exec({pickedColor}) ?? []; return red < green && green < blue; }}");
        await Expect(swatches.First).ToHaveCSSAsync("background-color", "rgb(138, 34, 85)");
        await AppMenuUtils.ClickItem(Page, _ => swatches.First);
        await Page.WaitForFunctionAsync($"color => {pickedColor} === color", tenantColor);
        await Page.Keyboard.PressAsync("Escape");

        // ---- Taken away again ----
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Remove, Exact = true }).ClickAsync();
        await Expect(logos).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TenantAccentColorReset, Exact = true }).ClickAsync();
        await Page.WaitForFunctionAsync($"color => {primaryColor} !== color", tenantColor);
        //#if (signalR == true)

        // ---- The assistant answers to the tenant's own name for it ----
        var assistantName = Setting(AppStrings.AppSettingAssistantNameDescription);
        await assistantName.GetByRole(AriaRole.Textbox).FillEnsuringStable("Sara");
        await SaveButton(assistantName).ClickAsync();

        var chat = Page.Locator(".open-panel-button");
        await Expect(chat).ToHaveAccessibleNameAsync(string.Format(AppStrings.AskAssistant, "Sara"));

        // ---- The chat, turned off for the tenant, goes without a restart too ----
        await Page.GetByRole(AriaRole.Combobox, new() { Name = AppStrings.AppSettingAiChat, Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = AppStrings.FeatureAccessOff, Exact = true }).ClickAsync();
        await SaveButton(Setting(AppStrings.AppSettingAiChatDescription)).ClickAsync();

        await Expect(chat).ToHaveCountAsync(0);
        //#endif
    }

    private const string primaryColor = "getComputedStyle(document.documentElement).getPropertyValue('--bit-clr-pri').trim().toLowerCase()";

    /// <summary>On the body, where the accent switcher sets it, and through a canvas, as Glass writes its colors as rgb().</summary>
    private const string pickedColor = "Object.assign(document.createElement('canvas').getContext('2d'), { fillStyle: getComputedStyle(document.body).getPropertyValue('--bit-clr-pri') }).fillStyle";

    private Task<string> PrimaryColor() => Page.EvaluateAsync<string>(primaryColor);

    private Task WaitForPrimaryColor(string color) => Page.WaitForFunctionAsync($"color => {primaryColor} === color", color);

    /// <summary>The app restarts softly in the new tenant, which closes the section that creates one.</summary>
    private async Task CreateTenant(string name)
    {
        await Page.GetByPlaceholder(AppStrings.EnterTenantName).First.FillEnsuringStable(name);

        var create = await SaveButton(Page.Locator("section")).ElementHandleAsync();
        await create.ClickAsync();
        await create.WaitForElementStateAsync(ElementState.Hidden);
        await Expect(Page.Locator(".tenant-card").Filter(new() { HasText = name })).ToBeVisibleAsync();
    }

    private ILocator Setting(string description) => Page.Locator("section.setting").Filter(new() { HasText = description });

    private static ILocator SaveButton(ILocator of) => of.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).Filter(new() { Visible = true }).First;
}
