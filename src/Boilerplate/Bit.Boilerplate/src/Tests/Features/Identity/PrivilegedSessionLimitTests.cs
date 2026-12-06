//+:cnd:noEmit
using Boilerplate.Server.Api;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user holds privileged access - the pages and actions behind it - on a limited number of devices at once, read from
/// settings. The device past the limit is signed in without it, is told why, and earns it back at its next refresh once
/// another device signs out. A tenant of her own can't lift the limit where another tenant sets it.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class PrivilegedSessionLimitTests : AppPageTest
{
    [TestMethod]
    public async Task PrivilegedSessionLimit()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // The other devices sign in through the app's api clients, on a server of their own sharing this one's database.
        await using var otherDevicesServer = new AppTestServer();
        await otherDevicesServer.Build().Start(cancellationToken);

        var limit = server.ApiApp.Services.GetRequiredService<ServerApiSettings>().Identity.MaxPrivilegedSessionsCount;
        var user = await TestUser.Create(server, cancellationToken);

        // Confirming the account signed her in once; she starts on no device.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.Where(us => us.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
        }

        //#if (module == "Admin" && multitenant == true)
        await JoinATenantWithTheDashboard(server, user.Id, cancellationToken);
        //#endif

        List<AppClient> devices = [];

        try
        {
            for (var device = 0; device < limit; device++)
            {
                var client = otherDevicesServer.CreateAppClient();
                devices.Add(client);

                Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken));
                Assert.AreEqual("true", PrivilegedClaim(await client.Services.GetRequiredService<IStorageService>().GetItem("access_token")), $"Device {device + 1} of {limit} isn't privileged.");
            }

            // The browser is one device too many.
            await user.SignIn(Page, server);
            Assert.AreEqual("false", PrivilegedClaim(await AccessTokenInTheBrowser()), "The device past the limit is privileged.");

            //#if (module == "Admin" && multitenant == true)
            await Page.GoToInApp(PageUrls.Dashboard);
            await Expect(Page).ToHaveTitleAsync(AppStrings.NotAuthorizedPageTitle);
            await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.TryRemovingOtherSessions })
                .Or(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TryRemovingOtherSessions }))).ToBeVisibleAsync();
            //#endif

            // Once another device signs out, its next refresh earns the privilege back. A page behind privileged access
            // starts one: the page that refuses it refreshes the token first, in case the new one carries what was missing.
            await devices[0].AuthManager.SignOut(cancellationToken);
            await Page.GoToInApp(PageUrls.Roles);

            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
            while (PrivilegedClaim(await AccessTokenInTheBrowser()) is not "true")
            {
                if (DateTimeOffset.UtcNow >= deadline)
                    Assert.Fail("The device never earned the privilege back after another one signed out.");

                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }

            //#if (module == "Admin" && multitenant == true)
            await Page.GoToInApp(PageUrls.Dashboard);
            await Expect(Page).ToHaveTitleAsync(AppStrings.DashboardPageTitle);
            //#endif
        }
        finally
        {
            foreach (var device in devices)
            {
                await device.DisposeAsync();
            }
        }

        //#if (multitenant == true)
        await ATenantOfHerOwnDoesNotLiftTheLimit(otherDevicesServer, limit, cancellationToken);
        //#endif
    }

    //#if (multitenant == true)
    /// <summary>
    /// A user at her limit in one tenant creates a tenant of her own, where she is its admin and can raise her own limit.
    /// Creating it doesn't raise it, and raising it there doesn't follow her back into the tenant that sets it.
    /// </summary>
    private static async Task ATenantOfHerOwnDoesNotLiftTheLimit(AppTestServer server, int limit, CancellationToken cancellationToken)
    {
        List<AppClient> devices = [];

        try
        {
            var firstDevice = server.CreateAppClient();
            devices.Add(firstDevice);

            var (email, userId) = await TestAccountUtils.CreateAndSignIn(firstDevice, cancellationToken);

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            await SwitchTenant(firstDevice, TenantConfiguration.FallbackTenantId, cancellationToken);

            for (var device = 1; device < limit; device++)
            {
                var client = server.CreateAppClient();
                devices.Add(client);
                await SignInWithAMailedCode(client, email, cancellationToken);
            }

            var cappedDevice = server.CreateAppClient();
            devices.Add(cappedDevice);
            Assert.AreEqual("false", PrivilegedClaim(await SignInWithAMailedCode(cappedDevice, email, cancellationToken)));

            await TestAccountUtils.Elevate(cappedDevice, email, cancellationToken);
            var ownTenant = await cappedDevice.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);

            Assert.AreEqual("false", PrivilegedClaim(await SwitchTenant(cappedDevice, ownTenant.Id, cancellationToken)), "Creating a tenant lifted the limit.");

            // As the tenant's admin she can give herself an unlimited number there...
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenantAdminRole = await dbContext.Roles.IgnoreQueryFilters().SingleAsync(role => role.TenantId == ownTenant.Id && role.Name == AppRoles.TenantAdmin, cancellationToken);

                await dbContext.RoleClaims.AddAsync(new()
                {
                    RoleId = tenantAdminRole.Id,
                    ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
                    ClaimValue = AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS.ToString(CultureInfo.InvariantCulture)
                }, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            Assert.AreEqual("true", PrivilegedClaim(await SwitchTenant(cappedDevice, ownTenant.Id, cancellationToken)));

            // ...but back in the tenant that sets the limit, where it's already reached, she isn't privileged.
            Assert.AreEqual("false", PrivilegedClaim(await SwitchTenant(cappedDevice, TenantConfiguration.FallbackTenantId, cancellationToken)),
                "The privilege earned in her own tenant followed her back into one that limits it.");
        }
        finally
        {
            foreach (var device in devices)
            {
                await device.DisposeAsync();
            }
        }
    }

    private static async Task<string> SwitchTenant(AppClient client, Guid tenantId, CancellationToken cancellationToken)
    {
        var refreshToken = await client.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
        var tokens = await client.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken, RequestedTenantId = tenantId }, cancellationToken);
        await client.AuthManager.StoreTokens(tokens);

        var tenantClaim = IAuthTokenProvider.ParseAccessToken(tokens.AccessToken!, validateExpiry: false).FindFirst(AppClaimTypes.TENANT_ID);
        Assert.IsNotNull(tenantClaim);
        Assert.AreEqual(tenantId.ToString(), tenantClaim.Value, "The switch didn't land in the tenant.");

        return tokens.AccessToken!;
    }

    private static async Task<string> SignInWithAMailedCode(AppClient client, string email, CancellationToken cancellationToken)
    {
        var identityController = client.GetController<IIdentityController>();
        await identityController.SendOtp(new() { Email = email }, null, cancellationToken);

        var otp = await client.Server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        var tokens = await identityController.SignIn(new() { Email = email, Otp = otp.Token }, cancellationToken);
        await client.AuthManager.StoreTokens(tokens);

        return tokens.AccessToken!;
    }
    //#endif

    //#if (module == "Admin" && multitenant == true)
    /// <summary>A tenant of her own whose role gives her the dashboard, which privileged access guards.</summary>
    private static async Task JoinATenantWithTheDashboard(AppTestServer server, Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var marker = Guid.NewGuid().ToString("N")[..10];
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"t-{marker}", Title = $"Test {marker}" };
        var roleName = $"dashboard-{marker}";
        var role = new Role { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant(), ConcurrencyStamp = Guid.NewGuid().ToString(), TenantId = tenant.Id };

        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
        // Accepted, so signing in selects this tenant.
        await dbContext.TenantMemberships.AddAsync(new TenantMembership { Id = Guid.NewGuid(), TenantId = tenant.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
        await dbContext.Roles.AddAsync(role, cancellationToken);
        await dbContext.RoleClaims.AddAsync(new RoleClaim { RoleId = role.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.AdminPanel.Dashboard_View }, cancellationToken);
        await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = role.Id, TenantId = tenant.Id }, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
    //#endif

    private async Task<string?> AccessTokenInTheBrowser() => await Page.EvaluateAsync<string?>("() => localStorage.getItem('access_token')");

    private static string? PrivilegedClaim(string? accessToken)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(accessToken), "There is no access token to read.");

        return IAuthTokenProvider.ParseAccessToken(accessToken!, validateExpiry: false).FindFirst(AppClaimTypes.PRIVILEGED_SESSION)?.Value;
    }
}
