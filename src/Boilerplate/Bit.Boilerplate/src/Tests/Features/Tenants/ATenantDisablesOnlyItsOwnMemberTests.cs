//+:cnd:noEmit
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Client.Core.Components.Pages.Tenants;
//#if (signalR == true)
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;
//#endif

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// An admin of a tenant who is no global admin disables a member in that tenant alone: the sessions signed into it end, and
/// the member still signs in and uses their other tenants. A global admin disables the account itself, in every tenant.
/// </summary>
[TestClass]
public class ATenantDisablesOnlyItsOwnMemberTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ATenantDisablesOnlyItsOwnMember()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            //#if (signalR == true)
            Register(configuration);
            //#endif
        }).Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (tenant, tenantTitle, adminId) = await CreateTenant(adminClient);
        var userManagement = adminClient.GetController<IUserManagementController>();

        // The member joined this tenant first, so it is the one a sign-in picks, and has a tenant of their own too.
        await using var elsewhere = server.CreateAppClient();
        var (email, memberId) = await TestAccountUtils.CreateAndSignIn(elsewhere, cancellationToken);
        await TestAccountUtils.SetPassword(server, memberId, cancellationToken);
        await AddMember(server, tenant.Id, memberId, acceptedOn: DateTimeOffset.UtcNow.AddDays(-1));
        await TestAccountUtils.Elevate(elsewhere, email, cancellationToken);
        var ownTenant = await elsewhere.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await elsewhere.AuthManager.SwitchTenant(ownTenant.Id, cancellationToken));

        await using var here = server.CreateAppClient();
        await SignIn(here, email);
        Assert.AreEqual(tenant.Id, await CurrentTenantId(here), "The control: a sign-in picks the tenant they joined first.");

        //#if (signalR == true)
        // An application they connected while signed into this tenant.
        var (verifier, challenge) = NewPkcePair();
        var approval = await here.GetController<IOAuthController>().Approve(Request(server, challenge, OAuthScopes.Chat, "/mcp"), cancellationToken);
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken);
        Assert.AreEqual(tenant.Id.ToString(), TenantIdOf(granted.GetProperty("access_token").GetString()!), "The control: the application reaches this tenant.");
        //#endif

        await userManagement.Disable(memberId, cancellationToken);

        // ---- Only the sessions signed into this tenant ended, the connected application's included ----
        Assert.AreSequenceEqual(new Guid?[] { ownTenant.Id }, await ReadSessionTenants(server, memberId));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsNull(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == memberId).Select(user => user.DisabledOn).SingleAsync(cancellationToken),
                "A tenant's admin disabled the whole account.");
        }

        //#if (signalR == true)
        Assert.AreEqual(HttpStatusCode.BadRequest, (await Refresh(server, granted.GetProperty("refresh_token").GetString()!, cancellationToken)).Status, "The application still reaches the tenant.");
        //#endif

        // ---- The tenant's Users page still lists them, as disabled in it, so they can be enabled again ----
        var listed = (await userManagement.WithQuery(ById(memberId)).GetUsers(cancellationToken)).Items.Single();
        Assert.IsNotNull(listed.DisabledInTenantOn);
        Assert.IsNull(listed.DisabledOn);

        // ---- They use their other tenant, see this one as disabled, and are told why they can't enter it ----
        Assert.IsFalse(string.IsNullOrWhiteSpace(await elsewhere.AuthManager.RefreshToken(requestedBy: nameof(ATenantDisablesOnlyItsOwnMember))));

        var tenants = await elsewhere.GetController<IUserController>().GetTenants(cancellationToken);
        Assert.AreEqual(TenantMembershipStatus.Disabled, tenants.Single(t => t.Id == tenant.Id).CurrentUserMembershipStatus);
        Assert.AreEqual(TenantMembershipStatus.Member, tenants.Single(t => t.Id == ownTenant.Id).CurrentUserMembershipStatus);

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => SwitchInto(elsewhere, tenant.Id));
        Assert.AreEqual(string.Format(AppStrings.UserDisabledInTenant, tenantTitle), refused.Message);
        Assert.AreEqual(ownTenant.Id, await CurrentTenantId(elsewhere), "Asking for a tenant that disabled them cost them the session they are in.");

        await SignIn(here, email);
        Assert.AreEqual(ownTenant.Id, await CurrentTenantId(here), "A sign-in picked the tenant that disabled them.");

        //#if (signalR == true)
        // Nor does an application they connect get into it.
        var naming = Request(server, challenge, OAuthScopes.Chat, "/mcp");
        naming.TenantId = tenant.Id.ToString();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => elsewhere.GetController<IOAuthController>().Approve(naming, cancellationToken));
        //#endif

        // ---- Leaving, declining or being invited again doesn't get them around it ----
        await TestAccountUtils.Elevate(elsewhere, email, cancellationToken);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => elsewhere.GetController<IUserController>().LeaveTenant(tenant.Id, cancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => adminClient.GetController<ITenantController>().InviteUser(new() { Email = email }, cancellationToken));
        Assert.IsNotNull(await ReadDisabledOn(server, tenant.Id, memberId), "The member is no longer disabled.");

        // ---- Enabled again, they enter it as before ----
        await userManagement.Enable(memberId, cancellationToken);
        await SwitchInto(elsewhere, tenant.Id);

        // ---- The tenant's activity log has both, under the tenant ----
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var logged = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters()
                .Where(entry => entry.AboutUserId == memberId && entry.UserId == adminId && entry.TenantId == tenant.Id && (entry.Action == AuditAction.Disabled || entry.Action == AuditAction.Enabled))
                .OrderBy(entry => entry.At)
                .Select(entry => entry.Action)
                .ToArrayAsync(cancellationToken);

            Assert.AreSequenceEqual(new[] { AuditAction.Disabled, AuditAction.Enabled }, logged);
        }

        // ---- Someone it has not, or not yet, as a member is not its to disable, and trying says nothing about them ----
        await using var strangerClient = server.CreateAppClient();
        var (_, strangerId) = await TestAccountUtils.CreateAndSignIn(strangerClient, cancellationToken);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => userManagement.Disable(strangerId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => userManagement.Enable(strangerId, cancellationToken));

        await using var globalAdminClient = server.CreateAppClient();
        var (_, globalAdminId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminId, cancellationToken);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => userManagement.Disable(globalAdminId, cancellationToken));

        await AddMember(server, tenant.Id, globalAdminId, DateTimeOffset.UtcNow);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => userManagement.Disable(globalAdminId, cancellationToken), "A tenant's admin disables a global admin who joined the tenant.");

        // ---- Removing a disabled member works as it does for anyone, and a later invitation starts over ----
        await userManagement.Disable(memberId, cancellationToken);
        await userManagement.Delete(memberId, cancellationToken);
        await adminClient.GetController<ITenantController>().InviteUser(new() { Email = email }, cancellationToken);
        Assert.AreEqual(TenantMembershipStatus.Invited, (await elsewhere.GetController<IUserController>().GetTenants(cancellationToken)).Single(t => t.Id == tenant.Id).CurrentUserMembershipStatus);
    }

    /// <summary>
    /// The person's only tenant disabled them: they still sign in, into no tenant, and the page that asks them to choose one
    /// says why this one can't be chosen. A session that was being saved while the tenant disabled them ends at its next refresh.
    /// </summary>
    [TestMethod]
    public async Task SomeoneWhoseOnlyTenantDisabledThemIsToldWhy()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (tenant, tenantTitle, _) = await CreateTenant(adminClient);

        await using var memberClient = server.CreateAppClient();
        var (email, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);
        await TestAccountUtils.SetPassword(server, memberId, cancellationToken);
        await AddMember(server, tenant.Id, memberId, DateTimeOffset.UtcNow);
        await SwitchInto(memberClient, tenant.Id);

        // The state alone, without ending the session, is what a sign-in or a switch that raced the admin leaves behind.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantMemberships
                .Where(tm => tm.TenantId == tenant.Id && tm.UserId == memberId)
                .ExecuteUpdateAsync(tm => tm.SetProperty(x => x.DisabledOn, DateTimeOffset.UtcNow), cancellationToken);
        }

        var refreshToken = await memberClient.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
        var ended = await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => memberClient.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken }, cancellationToken));
        Assert.AreEqual(string.Format(AppStrings.UserDisabledInTenant, tenantTitle), ended.Message);

        await SignIn(memberClient, email);
        Assert.IsNull(await CurrentTenantId(memberClient));
        Assert.AreEqual(email, (await memberClient.GetController<IUserController>().GetCurrentUser(cancellationToken)).Email);

        var tenants = await memberClient.GetController<IUserController>().GetTenants(cancellationToken);
        await using var ctx = server.CreateBunitContext();
        var list = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<TenantSwitchList>(switchList => switchList
                .Add(p => p.Tenants, tenants)
                .Add(p => p.OnSwitch, _ => Task.CompletedTask)));

        Assert.Contains(string.Format(AppStrings.UserDisabledInTenant, tenantTitle), System.Net.WebUtility.HtmlDecode(list.Markup));
        Assert.IsEmpty(list.FindAll("button"), "A tenant that disabled them is offered to switch into.");
    }

    /// <summary>
    /// A global admin disables the account, which every tenant then shows and none of their admins can undo. Enabling it
    /// leaves what a tenant disabled as it was, and a global admin signed into that tenant enables it there: the way back
    /// for a tenant with nobody else to do it.
    /// </summary>
    [TestMethod]
    public async Task AGlobalAdminDisablesTheAccountInEveryTenant()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var globalAdminClient = server.CreateAppClient();
        var (globalAdminEmail, globalAdminId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminId, cancellationToken);
        await TestAccountUtils.Elevate(globalAdminClient, globalAdminEmail, cancellationToken);
        var everyone = globalAdminClient.GetController<IUserManagementController>();

        await using var adminClient = server.CreateAppClient();
        await using var otherAdminClient = server.CreateAppClient();
        var (tenant, _, _) = await CreateTenant(adminClient);
        var (otherTenant, _, _) = await CreateTenant(otherAdminClient);
        var userManagement = adminClient.GetController<IUserManagementController>();

        await using var memberClient = server.CreateAppClient();
        var (email, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);
        await TestAccountUtils.SetPassword(server, memberId, cancellationToken);
        await AddMember(server, tenant.Id, memberId, DateTimeOffset.UtcNow.AddDays(-1));
        await AddMember(server, otherTenant.Id, memberId, DateTimeOffset.UtcNow);
        await SwitchInto(memberClient, otherTenant.Id);

        await userManagement.Disable(memberId, cancellationToken);
        await everyone.Disable(memberId, cancellationToken);

        Assert.IsEmpty(await ReadSessionTenants(server, memberId), "A session in another tenant outlived the account.");
        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignIn(memberClient, email));
        Assert.AreEqual(AppStrings.UserDisabled, refused.Message);

        foreach (var client in new[] { adminClient, otherAdminClient })
        {
            var listed = (await client.GetController<IUserManagementController>().WithQuery(ById(memberId)).GetUsers(cancellationToken)).Items.Single();
            Assert.IsNotNull(listed.DisabledOn, "A tenant doesn't show that the account is disabled.");
        }

        // The tenant's admin enables their own part of it, and the account stays disabled.
        await userManagement.Enable(memberId, cancellationToken);
        Assert.IsNull(await ReadDisabledOn(server, tenant.Id, memberId));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignIn(memberClient, email));

        // Enabled by the global admin, the account signs in, and what the tenant disabled meanwhile stays disabled in it.
        await userManagement.Disable(memberId, cancellationToken);
        await everyone.Enable(memberId, cancellationToken);
        await SignIn(memberClient, email);
        Assert.AreEqual(otherTenant.Id, await CurrentTenantId(memberClient));
        Assert.IsNotNull(await ReadDisabledOn(server, tenant.Id, memberId), "Enabling the account enabled the member in a tenant that disabled them.");

        await SwitchInto(globalAdminClient, tenant.Id);
        await everyone.Enable(memberId, cancellationToken);
        await SwitchInto(memberClient, tenant.Id);

        // Deleting a disabled account works as it does for any.
        await everyone.Disable(memberId, cancellationToken);
        await everyone.Delete(memberId, cancellationToken);
        Assert.IsEmpty((await everyone.WithQuery(ById(memberId)).GetUsers(cancellationToken)).Items);
    }

    private static string ById(Guid userId) => new ODataQuery { Filter = $"Id eq {userId}" }.ToString()!;

    /// <summary>A new user on <paramref name="client"/> creates a tenant, which makes them its admin, and steps up.</summary>
    private async Task<(TenantDto Tenant, string Title, Guid AdminId)> CreateTenant(AppClient client)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        var tenant = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        await SwitchInto(client, tenant.Id);

        return (tenant, tenant.Title ?? tenant.Name!, userId);
    }

    /// <summary>As the app switches: through the refresh, whose refusal AuthManager would show rather than throw.</summary>
    private async Task SwitchInto(AppClient client, Guid tenantId)
    {
        var refreshToken = await client.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
        var tokens = await client.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken, RequestedTenantId = tenantId }, TestContext.CancellationToken);
        await client.AuthManager.StoreTokens(tokens);

        Assert.AreEqual(tenantId, await CurrentTenantId(client));
    }

    private Task<bool> SignIn(AppClient client, string email)
    {
        return client.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, TestContext.CancellationToken);
    }

    private static async Task<Guid?> CurrentTenantId(AppClient client)
    {
        return IAuthTokenProvider.ParseAccessToken(await client.Services.GetRequiredService<IStorageService>().GetItem("access_token"), validateExpiry: false).GetTenantId();
    }

    private async Task AddMember(AppTestServer server, Guid tenantId, Guid userId, DateTimeOffset acceptedOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenantId, UserId = userId, AcceptedOn = acceptedOn }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);
    }

    private async Task<DateTimeOffset?> ReadDisabledOn(AppTestServer server, Guid tenantId, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantMemberships
            .Where(tm => tm.TenantId == tenantId && tm.UserId == userId).Select(tm => tm.DisabledOn).SingleAsync(TestContext.CancellationToken);
    }

    private async Task<Guid?[]> ReadSessionTenants(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
            .Where(session => session.UserId == userId).Select(session => session.TenantId).ToArrayAsync(TestContext.CancellationToken);
    }
}
