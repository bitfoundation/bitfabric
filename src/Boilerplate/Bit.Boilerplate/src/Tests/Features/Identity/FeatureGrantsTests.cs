//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class FeatureGrantsTests : AppPageTest
{
    /// <summary>
    /// A feature granted to a signed-in user opens its page on her next visit, on the same session - the refusal refreshes
    /// her token before deciding - whether a global admin grants it or her store's admin gives it to her user group after
    /// the step-up code. Taken away, it is gone once she signs in again.
    /// </summary>
    [TestMethod]
    public async Task FeatureGrants()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var member = await TestUser.Create(server, cancellationToken);
        //#if (multitenant == true)
        // A user group of the run's own in the seeded store, with her in it: editing a seeded one would leave an admin
        // feature on every test user's group when a run dies half way.
        var userGroupName = await AddToANewUserGroupOfTheStore(server, member.Id);
        //#endif

        await member.SignIn(Page, server);
        var sessions = await CountSessions(server, member.Id);

        // ---- Signed in, just not allowed ----
        await Page.GoToInApp(PageUrls.Users);

        await Expect(Page.GetByText(AppStrings.ForbiddenException, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder)).ToHaveCountAsync(0);

        // ---- Granted while she is signed in, the page opens on her next visit ----
        var grantId = await GrantUsersManage(server, member.Id);

        try
        {
            await Page.GoToInApp(PageUrls.Home);
            await Page.GoToInApp(PageUrls.Users);

            await Expect(Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder)).ToBeVisibleAsync();
            await Expect(Page.GetByText(AppStrings.ForbiddenException, new() { Exact = true })).ToHaveCountAsync(0);

            Assert.AreEqual(sessions, await CountSessions(server, member.Id), "The page opened on a new session, so it took a sign-in rather than a token refresh.");

            //#if (multitenant == true)
            // ---- Her store's admin gives her user group a feature in the roles page, after the step-up code ----
            await Page.GoToInApp(PageUrls.Roles);
            await Expect(Page).ToHaveTitleAsync(AppStrings.NotAuthorizedPageTitle);

            await using var adminContext = await NewBrowserContext(server);
            var adminPage = await adminContext.NewPageAsync();

            // The seeded store's admin, who isn't a global admin; she only acts here, on the run's own group.
            await new TestUser(Guid.Empty, "store-admin@bitfabric.co", "12345678").SignIn(adminPage, server);

            // Just signed in with a password and no two-factor, so her session can't be elevated yet: the change must be challenged.
            await SetUserGroupRolesManageFeature(adminPage, server, userGroupName, granted: true, elevationIsRequired: true);

            await Page.GoToInApp(PageUrls.Home);
            await Page.GoToInApp(PageUrls.Roles);
            await Expect(Page).ToHaveTitleAsync(AppStrings.RolesPageTitle);

            Assert.AreEqual(sessions, await CountSessions(server, member.Id));

            // Still elevated from the grant, so this one may go through without a prompt.
            await SetUserGroupRolesManageFeature(adminPage, server, userGroupName, granted: false, elevationIsRequired: false);
            //#endif
        }
        finally
        {
            await RevokeGrant(server, grantId);
        }

        // ---- Taken away, the features are gone once she signs in again ----
        await SignOut(Page, server);
        await member.SignIn(Page, server);

        await Page.GoToInApp(PageUrls.Users);
        await Expect(Page.GetByText(AppStrings.ForbiddenException, new() { Exact = true })).ToBeVisibleAsync();

        //#if (multitenant == true)
        await Page.GoToInApp(PageUrls.Roles);
        await Expect(Page).ToHaveTitleAsync(AppStrings.NotAuthorizedPageTitle);
        //#endif
    }

    private async Task<int> CountSessions(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(session => session.UserId == userId, TestContext.CancellationToken);
    }

    /// <summary>
    /// The way an admin grants it: a user group carrying the feature, with her in it. Unlimited privileged sessions too, as
    /// the users page also needs a privileged one.
    /// </summary>
    private async Task<Guid> GrantUsersManage(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var roleName = $"grant-{Guid.NewGuid():N}";
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Name = roleName,
            NormalizedName = roleName.ToUpperInvariant(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await dbContext.Roles.AddAsync(role, TestContext.CancellationToken);
        await dbContext.RoleClaims.AddRangeAsync([
            new RoleClaim { RoleId = role.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Users_Manage },
            new RoleClaim { RoleId = role.Id, ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS, ClaimValue = AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS.ToString(CultureInfo.InvariantCulture) }
        ], TestContext.CancellationToken);
        await dbContext.UserRoles.AddAsync(new UserRole
        {
            UserId = userId,
            RoleId = role.Id,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        }, TestContext.CancellationToken);

        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return role.Id;
    }

    private static async Task RevokeGrant(AppTestServer server, Guid roleId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.UserRoles.Where(userRole => userRole.RoleId == roleId).ExecuteDeleteAsync(CancellationToken.None);
        await dbContext.RoleClaims.Where(roleClaim => roleClaim.RoleId == roleId).ExecuteDeleteAsync(CancellationToken.None);
        await dbContext.Roles.Where(role => role.Id == roleId).ExecuteDeleteAsync(CancellationToken.None);
    }

    private async Task SignOut(IPage page, AppTestServer server)
    {
        await page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        // A click landing before the app listens to the header is lost.
        await page.WaitForBlazorInteractive();
        await page.Locator(".menu-chevron").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut }).ClickAsync();

        // The dialog's own button carries the same label as the menu's.
        await Expect(page.GetByText(AppStrings.SignOutPrompt)).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut }).Last.ClickAsync();
        await Expect(page.GetByText(AppStrings.SignOutPrompt)).ToBeHiddenAsync();
    }

    //#if (multitenant == true)
    private async Task<string> AddToANewUserGroupOfTheStore(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Short enough to read in the user groups list, where the test clicks it.
        var userGroupName = $"test-{Guid.NewGuid().ToString("N")[..8]}";
        var userGroup = new Role { Id = Guid.NewGuid(), Name = userGroupName, NormalizedName = userGroupName.ToUpperInvariant(), TenantId = TenantConfiguration.FallbackTenantId };

        await dbContext.Roles.AddAsync(userGroup, TestContext.CancellationToken);
        await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = userGroup.Id, TenantId = TenantConfiguration.FallbackTenantId }, TestContext.CancellationToken);

        // Accepted, which is what selects the store at her sign-in, and so what brings the group's features into her token.
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);

        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return userGroupName;
    }

    /// <summary>
    /// Adds or removes Roles_Manage on the user group from the roles page. Where <paramref name="elevationIsRequired"/>,
    /// a missing step-up prompt fails the run: a change made right after a password sign-in has to be challenged.
    /// </summary>
    private async Task SetUserGroupRolesManageFeature(IPage page, AppTestServer server, string userGroupName, bool granted, bool elevationIsRequired)
    {
        await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Roles).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        var userGroupsCard = page.Locator(".list-pane");

        // A group that is always there leaving the list is what says the search ran; seeing it first is what makes its
        // absence mean anything, and a value typed before hydration is discarded.
        var membersUserGroup = userGroupsCard.GetByText(AppRoles.Members, new() { Exact = true });

        await page.WaitForBlazorInteractive();
        await Expect(membersUserGroup).ToBeVisibleAsync();

        // Selected, the members group says what it is, and another group doesn't.
        var membersHint = page.GetByText(AppStrings.MembersUserGroupHint);
        await membersUserGroup.ClickAsync();
        await Expect(membersHint).ToBeVisibleAsync();

        await userGroupsCard.GetByPlaceholder(AppStrings.SearchRolesPlaceholder).FillEnsuringStable(userGroupName, until: () => membersUserGroup.IsHiddenAsync());
        await Expect(membersUserGroup).ToBeHiddenAsync();

        await userGroupsCard.GetByText(userGroupName, new() { Exact = true }).ClickAsync();
        await Expect(membersHint).ToBeHiddenAsync();
        await page.GetByText(AppStrings.Features, new() { Exact = true }).ClickAsync();

        // The tab's search narrows the list down to the feature, and leaves its group's other features out.
        var featureCheckbox = page.GetByRole(AriaRole.Checkbox, new() { Name = AppStrings.FeatureRolesManage });
        var otherFeature = page.GetByText(AppStrings.FeatureUsersManage, new() { Exact = true });

        // The header of a group of features closes it without changing a grant, and the search opens it again.
        await page.Locator(".features-editor").GetByRole(AriaRole.Button, new() { Name = AppStrings.FeatureGroupManagement }).ClickAsync();
        await Expect(featureCheckbox).ToBeHiddenAsync();

        await page.GetByPlaceholder(AppStrings.SearchFeaturesPlaceholder).FillAsync(AppStrings.FeatureRolesManage);

        // Disabled, and unchecked, until the group's claims have loaded.
        await Expect(featureCheckbox).ToBeEnabledAsync();
        await Expect(featureCheckbox).ToBeCheckedAsync(new() { Checked = granted is false });
        await Expect(otherFeature).ToBeHiddenAsync();

        await page.GetByText(AppStrings.FeatureRolesManage, new() { Exact = true }).ClickAsync();

        var otpPrompt = page.Locator(".bit-otp-inp").First;
        var elevationWasChallenged = true;

        if (elevationIsRequired)
        {
            await otpPrompt.WaitForAsync();
        }
        else
        {
            try
            {
                await otpPrompt.WaitForAsync(new() { Timeout = (float)TimeSpan.FromSeconds(10).TotalMilliseconds });
            }
            catch (TimeoutException)
            {
                elevationWasChallenged = false;
            }
        }

        if (elevationWasChallenged)
        {
            var captured = await server.WaitForCapturedEmail("store-admin@bitfabric.co", capturedEmail => capturedEmail.Kind is CapturedEmailKind.ElevatedAccess, TestContext.CancellationToken);
            await BitOtpInputUtils.FillOtpInputs(page, captured.Token!);
        }

        // The change runs over the circuit, out of Playwright's sight, so its checkbox flipping is what says it was saved.
        await Expect(featureCheckbox).ToBeCheckedAsync(new() { Checked = granted });
    }
    //#endif
}
