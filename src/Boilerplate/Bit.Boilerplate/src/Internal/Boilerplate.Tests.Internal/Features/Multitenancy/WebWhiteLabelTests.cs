using Microsoft.Playwright.TestAdapter;
using Boilerplate.Tests.Features.Tenants;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Multitenancy;

/// <summary>
/// One deployment serves two stores, each at an address of its own with a logo, a color, an assistant and products of its
/// own. Summit has two: a sub domain, which the app finds by the store's name, and a domain of its own, by the whole host.
/// Which one a visit gets is worked out again on each way to the api - the prerender, the calls of Blazor Server and of
/// WebAssembly, and the socket the chatbot answers over - and each goes through Cloudflare its own way, so one of them can
/// show or answer for the wrong store while the others are right.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebWhiteLabelTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    [DataRow(DeployedApps.Summit, "Server", DisplayName = "Summit on Blazor Server")]
    [DataRow(DeployedApps.Summit, "WebAssembly", DisplayName = "Summit on WebAssembly")]
    [DataRow(DeployedApps.SummitCustomDomain, "Server", DisplayName = "Summit's own domain on Blazor Server")]
    [DataRow(DeployedApps.SummitCustomDomain, "WebAssembly", DisplayName = "Summit's own domain on WebAssembly")]
    [DataRow(DeployedApps.Willow, "WebAssembly", DisplayName = "Willow on WebAssembly")]
    public async Task AStoresAddress_Should_ShowThatStore_FromTheFirstHtmlToTheChatbot(string address, string renderer)
    {
        var (summit, willow) = await ReadStores();
        var (store, otherStore) = address is DeployedApps.Willow ? (willow, summit) : (summit, willow);

        await Page.GotoAsync(address);

        await LoadOn(Page, renderer, address);

        // Asked for apart from the page: Playwright's Firefox can't read a page that came from its cache compressed with zstd.
        AssertHtmlShows(await (await Page.APIRequest.GetAsync(address)).TextAsync(), store, otherStore);

        await AssertAppShows(store, otherStore);
        await AssertChatbotIs(store, otherStore);
        await AssertServerAnswersFor(store, renderer);
    }

    /// <summary>
    /// A member's own store goes ahead of the address's: Willow's member who signs in at Summit's address gets Willow, at once
    /// and on the next visit.
    /// </summary>
    [TestMethod]
    [DataRow("Server", DisplayName = "Blazor Server")]
    [DataRow("WebAssembly", DisplayName = "WebAssembly")]
    public async Task AMember_Should_SeeTheirOwnStore_AtAnotherStoresAddress(string renderer)
    {
        var (summit, willow) = await ReadStores();

        await Page.GotoAsync(summit.Address);
        await LoadOn(Page, renderer, summit.Address);
        await AssertAppShows(summit, willow);

        await SignIn(Page, WillowUser.Email, WillowUser.Password);
        await Page.GoToInApp(PageUrls.Home);
        await AssertAppShows(willow, summit);

        await LoadOn(Page, renderer, summit.Address);
        await AssertAppShows(willow, summit);
        await AssertChatbotIs(willow, summit);

        // Blazor Server's pages are prerendered as a visitor's, whoever is signed in. Asked for past the browser's cache, which
        // may still hold the page this visitor opened before signing in.
        if (renderer is "WebAssembly")
        {
            AssertHtmlShows(await (await Page.APIRequest.GetAsync(summit.Address)).TextAsync(), willow, summit);
        }

        await AssertServerAnswersFor(willow, renderer);
    }

    private static void AssertHtmlShows(string html, Store store, Store otherStore)
    {
        html = WebUtility.HtmlDecode(html);

        Assert.Contains(LogoPath(store), html, $"The html doesn't have {store.Name}'s logo.");
        Assert.DoesNotContain(LogoPath(otherStore), html, $"{store.Name}'s html has {otherStore.Name}'s logo.");

        Assert.Contains(AskAssistant(store), html, $"The html doesn't name {store.Name}'s assistant.");
        Assert.DoesNotContain(AskAssistant(otherStore), html, $"{store.Name}'s html names {otherStore.Name}'s assistant.");

        AssertColor(store, inPage: store.Color is null || html.Contains($"--bit-clr-pri:{store.Color}", StringComparison.OrdinalIgnoreCase));
        AssertColor(store, inPage: otherStore.Color is null || html.Contains($"--bit-clr-pri:{otherStore.Color}", StringComparison.OrdinalIgnoreCase) is false);

        Assert.Contains(product => html.Contains(product, StringComparison.Ordinal), store.Products, $"The html sells nothing of {store.Name}'s.");
        Assert.DoesNotContain(product => html.Contains(product, StringComparison.Ordinal), otherStore.Products, $"{store.Name}'s html sells {otherStore.Name}'s products.");

        static void AssertColor(Store store, bool inPage) => Assert.IsTrue(inPage, $"The html isn't in {store.Name}'s color.");
    }

    /// <summary>The home page, once the app has started in it.</summary>
    private async Task AssertAppShows(Store store, Store otherStore)
    {
        await WaitUntilInteractive(Page);
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator(".open-panel-button")).ToHaveAccessibleNameAsync(AskAssistant(store));

        await Expect(Page.Locator($"img[src*='{LogoPath(store)}']").Filter(new() { Visible = true }).First).ToBeVisibleAsync();
        await Expect(Page.Locator($"img[src*='{LogoPath(otherStore)}']")).ToHaveCountAsync(0);

        await Page.WaitForFunctionAsync("""
            ([color, otherColor]) => {
                const shown = getComputedStyle(document.documentElement).getPropertyValue('--bit-clr-pri').trim().toLowerCase();
                return color ? shown === color : shown !== otherColor;
            }
            """, new[] { store.Color, otherStore.Color });

        await Expect(Page.GetByText(AnyOf(store.Products)).First).ToBeVisibleAsync();
        await Expect(Page.GetByText(AnyOf(otherStore.Products))).ToHaveCountAsync(0);

        static Regex AnyOf(string[] products) => new($"^({string.Join('|', products.Select(Regex.Escape))})$");
    }

    /// <summary>
    /// The panel's title comes with the page, while the answer comes from what the server told the model over the socket.
    /// </summary>
    private async Task AssertChatbotIs(Store store, Store otherStore)
    {
        const string question = "What is your name?";

        var answer = await (await AiChatPanel.Open(Page)).Ask(question);

        Assert.MatchesRegex($@"\b{Regex.Escape(store.AssistantName)}\b", answer, $"{store.Name}'s chatbot doesn't know its own name.");
        Assert.DoesNotMatchRegex($@"\b{Regex.Escape(otherStore.AssistantName)}\b", answer, $"{store.Name}'s chatbot takes itself for {otherStore.Name}'s.");
    }

    private async Task AssertServerAnswersFor(Store store, string renderer)
    {
        // Playwright's webkit freezes on this page (See ClientIpForwardingTests).
        if (PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Webkit)
            return;

        await LoadOn(Page, renderer, new Uri(new Uri(Page.Url), PageUrls.Diagnostic).ToString());

        await DiagnosticPageTenantUtils.AssertTenant(Page, store.TenantId);

        // The server compiles code at run time, and WebAssembly interprets it or was compiled ahead of time.
        await Expect(Page.Locator(".pairs .key:text-is('IsDynamicCodeCompiled') + .value")).ToHaveTextAsync(renderer is "Server" ? "True" : "False");
    }

    private static string LogoPath(Store store) => $"{store.LogoId}/{AttachmentKind.TenantLogo}";

    private static string AskAssistant(Store store) => string.Format(AppStrings.AskAssistant, store.AssistantName);

    private async Task<(Store Summit, Store Willow)> ReadStores()
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        var summit = await ReadStore(TenantConfiguration.SummitTenantId, DeployedApps.Summit);
        var willow = await ReadStore(TenantConfiguration.FallbackTenantId, DeployedApps.Willow);

        Assert.AreNotEqual(summit.LogoId, willow.LogoId, "The two stores look the same, so nothing here could tell one from the other.");
        Assert.AreNotEqual(summit.Color, willow.Color, "The two stores look the same, so nothing here could tell one from the other.");
        Assert.AreNotEqual(summit.AssistantName, willow.AssistantName, "The two stores' assistants have one name, so nothing here could tell one from the other.");

        return (summit, willow);

        async Task<Store> ReadStore(Guid tenantId, string address)
        {
            var tenant = await dbContext.Tenants.IgnoreQueryFilters().SingleAsync(t => t.Id == tenantId, TestContext.CancellationToken);

            // The store's own name for it, else the whole app's, else the one the app ships with.
            var assistantName = await dbContext.AppSettings.IgnoreQueryFilters()
                .Where(setting => setting.Key == nameof(SharedSettings.AssistantName) && (setting.TenantId == tenantId || setting.TenantId == null))
                .OrderBy(setting => setting.TenantId == null)
                .Select(setting => setting.Value)
                .FirstOrDefaultAsync(TestContext.CancellationToken)
                ?? globalApiClient.Services.GetRequiredService<IConfiguration>()[nameof(SharedSettings.AssistantName)]!;

            var products = await dbContext.Products.IgnoreQueryFilters()
                .Where(product => product.TenantId == tenantId && product.IsPublished)
                .Select(product => product.Name!)
                .ToArrayAsync(TestContext.CancellationToken);

            // The app darkens a color that text in it wouldn't read well in.
            var color = tenant.AccentColor is null ? null : TenantAccentStyle.CreateTheme(tenant.AccentColor, AppThemePresets.LightBackground, isDark: false).Color.Primary.Main!.ToLowerInvariant();

            return new(tenantId, tenant.Title!, address, tenant.LogoId!.Value, color, assistantName, products);
        }
    }

    private sealed record Store(Guid TenantId, string Name, string Address, Guid LogoId, string? Color, string AssistantName, string[] Products);
}
