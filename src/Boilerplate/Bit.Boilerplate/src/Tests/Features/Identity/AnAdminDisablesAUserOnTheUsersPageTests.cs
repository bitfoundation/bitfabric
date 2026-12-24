//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A global admin disables a user on the Users page, after a confirmation. The page then shows them as disabled, and their
/// sign-in page tells them why they can't get in, until the admin enables them there.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AnAdminDisablesAUserOnTheUsersPageTests : AppPageTest
{
    [TestMethod]
    public async Task AnAdminDisablesAUserOnTheUsersPage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await GrantGlobalAdmin(server, admin.Id);

        // A mailed code gives the step-up too, so disabling asks for none.
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);
        await Page.GoToInApp(PageUrls.Users);
        await Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder).FillEnsuringStable(user.Email);

        var row = Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true }).GetByRole(AriaRole.Option).Filter(new() { HasText = user.Email });
        await row.ClickAsync();
        await Expect(row.GetByText(AppStrings.Disabled, new() { Exact = true })).ToHaveCountAsync(0);

        await DisableButton(Page).ClickAsync();

        var dialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.GetByText(string.Format(AppStrings.DisableUserConfirmMessage, user.Email))).ToBeVisibleAsync();
        await DisableButton(dialog).ClickAsync();

        await Expect(row.GetByText(AppStrings.Disabled, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppStrings.AccountDisabled, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppStrings.NoActiveSession, new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(DisableButton(Page)).ToHaveCountAsync(0);

        await using var usersContext = await NewBrowserContext(server);
        var usersPage = await usersContext.NewPageAsync();
        await usersPage.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await SignInPanelUtils.SubmitCredentials(usersPage, user.Email, user.Password);
        await Expect(BitSnackBarUtils.GetSnackBar(usersPage, AppStrings.UserDisabled)).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Enable, Exact = true }).ClickAsync();

        await Expect(row.GetByText(AppStrings.Disabled, new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(DisableButton(Page)).ToBeVisibleAsync();

        await user.SignIn(usersPage, server);
    }

    private static ILocator DisableButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Disable, Exact = true });

    private static ILocator DisableButton(ILocator dialog) => dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Disable, Exact = true });

    private async Task<TestAccountUtils.GlobalAdminGrant> GrantGlobalAdmin(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);
        await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = globalAdminRoleId }, TestContext.CancellationToken);
        //#if (multitenant == true)
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        //#endif
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return new(server, userId);
    }
}
