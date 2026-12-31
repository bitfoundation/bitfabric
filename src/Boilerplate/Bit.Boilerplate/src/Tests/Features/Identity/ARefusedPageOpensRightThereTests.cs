//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The menu shows a management page to everyone who may use it, whatever their session still lacks. Opening it asks for that
/// right there, one step at a time, and the page opens at the same address once nothing is missing.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ARefusedPageOpensRightThereTests : AppPageTest
{
    [TestMethod]
    public async Task ARefusedPageOpensRightThere()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var user = await TestUser.CreateAndSignIn(Page, server, cancellationToken);
        //#if (module == "Sales")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        var menu = Page.Locator(".top-bar nav.sections");
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#else
        var menu = Page.Locator(".nav-panel").First;
        //#endif
        var management = menu.GetByRole(AriaRole.Button, new() { Name = AppStrings.Management, Exact = true });

        // Someone who may use no management page finds none in the menu.
        await Page.GoToInApp(PageUrls.Users);
        //#if (multitenant == true)
        await Expect(Page.GetByText(AppStrings.NotAuthorizedNoTenantTitle)).ToBeVisibleAsync();
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        await Expect(Page.GetByText(AppStrings.NotAuthorizedAccessTitle)).ToBeVisibleAsync();
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        await Expect(management).ToHaveCountAsync(0);

        await using var grant = await GrantGlobalAdmin(server, user.Id);
        await user.SignIn(Page, server);
        await Page.GoToInApp(PageUrls.Settings);
        //#if (module == "Sales")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        // SalesTopBarTests opens a page from the bar.
        await Expect(management).ToBeVisibleAsync();
        await Page.GoToInApp(PageUrls.Users);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#else
        await management.ClickAsync();
        await menu.GetByRole(AriaRole.Link, new() { Name = AppStrings.Users, Exact = true }).ClickAsync();
        //#endif
        //#if (multitenant == true)

        //#if (module != "Sales")
        // A global admin who is in no tenant yet: the menu names none either.
        await Expect(menu.GetByText(AppStrings.SelectATenant)).ToBeVisibleAsync();
        //#endif
        await Expect(Page.GetByText(string.Format(AppStrings.NotAuthorizedStepsLeft, 2))).ToBeVisibleAsync();

        await PickTheSeededTenant(server);
        //#endif

        // A password sign-in hasn't confirmed it's them. The code goes only when they ask for it.
        await Expect(Page.GetByText(AppStrings.NotAuthorizedVerifyMessage)).ToBeVisibleAsync();
        await Expect(Page).ToHaveTitleAsync(AppStrings.ElevatedAccessTitle);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ElevatedAccessSendCode, Exact = true }).ClickAsync();

        var stepUpCode = await server.WaitForCapturedEmail(user.Email, captured => captured.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page, stepUpCode.Token!);

        await Expect(Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder)).ToBeVisibleAsync();
        Assert.EndsWith(PageUrls.Users, new Uri(Page.Url).AbsolutePath, "The page has to open where it was asked for.");

        // The next management page opens straight away.
        await Page.GoToInApp(PageUrls.AppSettings);
        await Expect(Page).ToHaveTitleAsync(AppStrings.AppSettingsTitle);
    }

    //#if (multitenant == true)
    private async Task PickTheSeededTenant(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var title = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants
            .Where(tenant => tenant.Id == TenantConfiguration.FallbackTenantId).Select(tenant => tenant.Title ?? tenant.Name).SingleAsync(TestContext.CancellationToken);

        // Other tests add tenants to the same database, so there may be enough of them for the search box to show.
        var search = Page.GetByPlaceholder(AppStrings.SearchTenants);
        var tenants = Page.GetByRole(AriaRole.List, new() { Name = AppStrings.YourTenants });
        var tenant = tenants.GetByRole(AriaRole.Button, new() { Name = title, Exact = true });
        await Expect(tenant.Or(search).First).ToBeVisibleAsync();

        if (await search.IsVisibleAsync())
        {
            await search.FillAsync(title!);

            // A click while the list still narrows down lands beside the button.
            await Expect(tenants.GetByRole(AriaRole.Button).Filter(new() { HasNotText = title })).ToHaveCountAsync(0);
        }

        await tenant.First.ClickAsync();
    }
    //#endif

    private async Task<TestAccountUtils.GlobalAdminGrant> GrantGlobalAdmin(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);
        await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = globalAdminRoleId }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return new(server, userId);
    }
}
