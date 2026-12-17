//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The nav panel draws the menu MainLayout.razor declares: an item inside an AuthorizeView shows only to someone its
/// policy lets through, and in its declared place, though it shows up only once the sign-in state is known, after the
/// items around it; a group shows only while one of its items does.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class NavPanelTests : AppPageTest
{
    /// <summary>The menu's items in the order MainLayout.razor declares them, each group followed by its own.</summary>
    private static readonly string[] declared =
    [
        AppStrings.Home,
        //#if (module == "Admin")
        AppStrings.AdminPanel, AppStrings.Dashboard, AppStrings.Categories, AppStrings.Products,
        //#endif
        //#if (offlineDb == true)
        AppStrings.OfflineTodoTitle,
        //#elseif (sample == true)
        AppStrings.Todo,
        //#endif
        AppStrings.Terms,
        AppStrings.About,
        AppStrings.Management, AppStrings.UserGroups, AppStrings.Users, AppStrings.AppSettingsTitle, AppStrings.AuditLogTitle, AppStrings.OAuthClients,
        //#if (signalR == true)
        AppStrings.SystemPromptsTitle,
        //#endif
        //#if (multitenant == true)
        AppStrings.ManageAllTenants,
        //#endif
        AppStrings.Settings
    ];

    [TestMethod]
    public async Task TheNavPanel_Should_ShowEachItemOnlyToWhoMayOpenIt_InItsDeclaredPlace()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(1366, 800);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Page.WaitForBlazorInteractive();

        // A visitor: the pages anyone may open, and no Management, whose pages each ask for a permission.
        var panel = Page.Locator(".nav-panel");
        await Expect(panel.GetByRole(AriaRole.Link, new() { Name = AppStrings.About, Exact = true })).ToBeVisibleAsync();
        var shown = await ShownItems();
        CollectionAssert.AreEqual(new[] { AppStrings.Home, AppStrings.Terms, AppStrings.About }, shown);

        // The seeded test account, the global admin: Management and Settings show up after the rest, and still take their places.
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
        var management = panel.GetByText(AppStrings.Management, new() { Exact = true });
        await Expect(management).ToBeVisibleAsync();
        await management.ClickAsync();
        await Expect(panel.GetByRole(AriaRole.Link, new() { Name = AppStrings.OAuthClients, Exact = true })).ToBeVisibleAsync();
        await Expect(panel.GetByRole(AriaRole.Link, new() { Name = AppStrings.Settings, Exact = true })).ToBeVisibleAsync();

        shown = await ShownItems();
        CollectionAssert.IsSubsetOf(new[] { AppStrings.Home, AppStrings.Terms, AppStrings.About, AppStrings.Management, AppStrings.OAuthClients, AppStrings.Settings }, shown);
        CollectionAssert.AreEqual(declared.Where(shown.Contains).ToArray(), shown, $"The panel shows {string.Join(", ", shown)}.");
    }

    /// <summary>The names of the items the panel shows, in the order it shows them, its footer's buttons left out.</summary>
    private async Task<string[]> ShownItems()
    {
        var texts = await Page.Locator(".nav-panel :is(a, button):not(.footer-stack *)").EvaluateAllAsync<string[]>("elements => elements.map(e => e.innerText.trim())");
        return [.. texts.Where(declared.Contains)];
    }
}
