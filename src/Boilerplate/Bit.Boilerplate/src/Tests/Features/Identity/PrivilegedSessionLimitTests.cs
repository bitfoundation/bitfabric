//+:cnd:noEmit
using Boilerplate.Server.Api;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user holds privileged access - the pages and actions behind it - on a limited number of devices at once, read from
/// settings. The device past the limit is signed in without it and earns it back at its next refresh once another device
/// signs out. A page behind it lists the other devices, and signing one out right there opens the page.
//#if (multitenant == true)
/// A tenant of her own doesn't lift the limit, and a higher number a global admin gives a tenant's user group holds only there.
//#endif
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

        var limit = server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value.Identity.MaxPrivilegedSessionsCount;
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

            // One device too many, until another one signs out and leaves it its place.
            var waitingDevice = otherDevicesServer.CreateAppClient();
            devices.Add(waitingDevice);
            Assert.IsFalse(await waitingDevice.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken));
            Assert.AreEqual("false", PrivilegedClaim(await waitingDevice.Services.GetRequiredService<IStorageService>().GetItem("access_token")), "The device past the limit is privileged.");

            await devices[0].AuthManager.SignOut(cancellationToken);
            Assert.AreEqual("true", PrivilegedClaim(await waitingDevice.AuthManager.RefreshToken(requestedBy: nameof(PrivilegedSessionLimit))),
                "The device didn't earn the privilege back after another one signed out.");

            // The browser is one device too many again.
            await user.SignIn(Page, server);
            Assert.AreEqual("false", PrivilegedClaim(await AccessTokenInTheBrowser()), "The device past the limit is privileged.");

            //#if (module == "Admin" && multitenant == true)
            await Page.GoToInApp(PageUrls.Dashboard);
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = AppStrings.NotAuthorizedDevicesTitle, Level = 2 })).ToBeVisibleAsync();

            var otherDevices = Page.GetByRole(AriaRole.List, new() { Name = AppStrings.OtherSessions }).GetByRole(AriaRole.Listitem);
            await Expect(otherDevices).ToHaveCountAsync(limit);
            await otherDevices.First.GetByRole(AriaRole.Button).ClickAsync();

            // A password proves less than signing a device out asks for.
            var stepUpCode = await server.WaitForCapturedEmail(user.Email, captured => captured.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
            await BitOtpInputUtils.FillOtpInputs(Page, stepUpCode.Token!);

            await Expect(Page).ToHaveTitleAsync(AppStrings.DashboardPageTitle);
            Assert.AreEqual(PageUrls.Dashboard, new Uri(Page.Url).AbsolutePath, "The page has to open where it was asked for.");
            Assert.AreEqual("true", PrivilegedClaim(await AccessTokenInTheBrowser()));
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
        await OnlyAGlobalAdminLiftsTheLimitInATenant(otherDevicesServer, limit, cancellationToken);
        //#endif
    }

    //#if (multitenant == true)
    /// <summary>
    /// A user at her limit creates a tenant of her own, where as its admin she has the same limit, until a user group of it
    /// that she is in gets a higher number, which only a global admin gives. That doesn't follow her back into the other tenant.
    /// </summary>
    private static async Task OnlyAGlobalAdminLiftsTheLimitInATenant(AppTestServer server, int limit, CancellationToken cancellationToken)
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

            // As the tenant's admin she has the same limit...
            Assert.AreEqual("false", PrivilegedClaim(await SwitchTenant(cappedDevice, ownTenant.Id, cancellationToken)), "Creating a tenant lifted the app's limit.");

            // ...until a user group of the tenant has a higher number...
            await JoinAnUnlimitedUserGroup(server, userId, ownTenant.Id, cancellationToken);
            Assert.AreEqual("true", PrivilegedClaim(await SwitchTenant(cappedDevice, ownTenant.Id, cancellationToken)), "The number the tenant's user group has didn't lift the limit there.");

            // ...but back in the other tenant, where the limit is already reached, she isn't privileged.
            Assert.AreEqual("false", PrivilegedClaim(await SwitchTenant(cappedDevice, TenantConfiguration.FallbackTenantId, cancellationToken)),
                "The privilege earned in one tenant followed her into another.");

            // A device that holds one of the places keeps it when it goes there and back.
            await SwitchTenant(firstDevice, ownTenant.Id, cancellationToken);
            Assert.AreEqual("true", PrivilegedClaim(await SwitchTenant(firstDevice, TenantConfiguration.FallbackTenantId, cancellationToken)),
                "Switching tenants cost the device its own place.");
        }
        finally
        {
            foreach (var device in devices)
            {
                await device.DisposeAsync();
            }
        }
    }

    private static async Task JoinAnUnlimitedUserGroup(AppTestServer server, Guid userId, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var roleName = $"unlimited-{Guid.NewGuid():N}";
        var role = new Role { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant(), ConcurrencyStamp = Guid.NewGuid().ToString(), TenantId = tenantId };

        await dbContext.Roles.AddAsync(role, cancellationToken);
        await dbContext.RoleClaims.AddAsync(new RoleClaim { RoleId = role.Id, ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS, ClaimValue = AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture) }, cancellationToken);
        await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = role.Id, TenantId = tenantId }, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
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
