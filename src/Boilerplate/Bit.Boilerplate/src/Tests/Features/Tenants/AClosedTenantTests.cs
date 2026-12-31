//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass]
public class AClosedTenantTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Only an admin of the tenant closes it, by typing its name. Everyone in it is signed out and sees until when it stays,
    /// and the admin, who goes on without a tenant, opens it again.
    /// </summary>
    [TestMethod]
    public async Task ATenantItsAdminCloses_Should_StayClosedUntilTheyOpenItAgain()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, _) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);
        await using var memberClient = server.CreateAppClient();
        var memberId = await TenantTestUtils.Join(memberClient, ownerClient, tenantId, cancellationToken);

        var owner = ownerClient.GetController<ITenantController>();
        var current = (await owner.GetCurrentTenant(cancellationToken))!;
        var name = current.DisplayName;
        Assert.AreEqual(30, current.ClosingDays);
        Assert.IsNull((await memberClient.GetController<ITenantController>().GetCurrentTenant(cancellationToken))!.ClosingDays);

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => memberClient.GetController<ITenantController>().Close(new() { Id = tenantId, Name = name }, cancellationToken), "A member closed the tenant.");
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => owner.Close(new() { Id = tenantId, Name = "another" }, cancellationToken), "The tenant was closed without its name.");

        var closed = await owner.Close(new() { Id = tenantId, Name = $" {name!.ToUpperInvariant()} " }, cancellationToken);

        Assert.IsFalse(closed.IsActive);
        Assert.IsLessThan(TimeSpan.FromMinutes(5), (DateTimeOffset.UtcNow.AddDays(30) - closed.DeletionOn!.Value).Duration());

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.IsFalse(await dbContext.UserSessions.AnyAsync(session => session.TenantId == tenantId || session.UserId == memberId, cancellationToken), "Somebody is still signed in to the closed tenant.");
        }

        var ownerEmail = (await ownerClient.GetController<IUserController>().GetCurrentUser(cancellationToken)).Email!;
        Assert.HasCount(1, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Where(e => e.Kind is CapturedEmailKind.TenantClosed && e.IsTo(ownerEmail)), "The admin wasn't told once.");

        await ownerClient.AuthManager.RefreshToken("test");
        Assert.IsNull((await ownerClient.AuthManager.GetAuthenticationStateAsync()).User.GetTenantId(), "The admin is still in the closed tenant.");
        Assert.IsFalse(await ownerClient.AuthManager.SwitchTenant(tenantId, cancellationToken), "The closed tenant was entered.");

        var listed = (await ownerClient.GetController<IUserController>().GetTenants(cancellationToken)).Single(tenant => tenant.Id == tenantId);
        Assert.AreEqual(closed.DeletionOn.Value.ToUnixTimeSeconds(), listed.DeletionOn!.Value.ToUnixTimeSeconds());
        Assert.AreEqual(30, listed.ClosingDays);

        Assert.IsTrue((await owner.OpenAgain(tenantId, cancellationToken)).IsActive);
        Assert.IsTrue(await ownerClient.AuthManager.SwitchTenant(tenantId, cancellationToken));
    }

    /// <summary>What a closed tenant's member sees of it: that it is closed and until when, with no way to open it.</summary>
    [TestMethod]
    public async Task AMember_Should_SeeThatTheirTenantIsClosed()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, _) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);
        await using var memberClient = server.CreateAppClient();
        await TenantTestUtils.Join(memberClient, ownerClient, tenantId, cancellationToken);
        await using var inviteeClient = server.CreateAppClient();
        var (inviteeEmail, _) = await TestAccountUtils.CreateAndSignIn(inviteeClient, cancellationToken);
        await ownerClient.GetController<ITenantController>().InviteUser(new() { Email = inviteeEmail }, cancellationToken);

        var deletionOn = DateTimeOffset.UtcNow.AddDays(3);
        await CloseInDatabase(server, tenantId, deletionOn, cancellationToken);

        var listed = (await memberClient.GetController<IUserController>().GetTenants(cancellationToken)).Single(tenant => tenant.Id == tenantId);
        Assert.AreEqual(deletionOn.ToUnixTimeSeconds(), listed.DeletionOn!.Value.ToUnixTimeSeconds());
        Assert.IsNull(listed.ClosingDays);

        Assert.DoesNotContain(tenant => tenant.Id == tenantId, await inviteeClient.GetController<IUserController>().GetTenants(cancellationToken), "An invitation to a closed tenant is still open.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => memberClient.GetController<ITenantController>().OpenAgain(tenantId, cancellationToken));
    }

    /// <summary>
    /// The daily job tells its admins once more, a few days before, and then deletes the tenant and every row that is its own.
    /// The people's accounts stay, with what the activity log says of them, and one row says the tenant was deleted.
    /// </summary>
    [TestMethod]
    public async Task AClosedTenant_Should_BeDeletedWithEverythingInIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var otherClient = server.CreateAppClient();
        var (otherTenantId, _) = await TenantTestUtils.CreateTenant(otherClient, cancellationToken);
        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);
        var ownerEmail = (await ownerClient.GetController<IUserController>().GetCurrentUser(cancellationToken)).Email!;
        var accountRowId = await FillEveryTable(server, tenantId, ownerId, cancellationToken);

        Assert.AreEqual("", await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: false), "This test leaves these tables empty, so it doesn't show that a deletion empties them.");

        await CloseInDatabase(server, tenantId, DateTimeOffset.UtcNow.AddDays(2), cancellationToken);
        await RunJob();
        await RunJob();

        Assert.HasCount(1, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Where(e => e.Kind is CapturedEmailKind.TenantDeletionReminder && e.IsTo(ownerEmail)), "The admin wasn't reminded once.");
        Assert.AreEqual("", await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: false), "Something was deleted before its time.");

        await CloseInDatabase(server, tenantId, DateTimeOffset.UtcNow.AddMinutes(-1), cancellationToken);
        await RunJob();

        Assert.AreEqual("", await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: true), "These tables still have rows of the deleted tenant.");

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.IsFalse(await dbContext.Tenants.AnyAsync(tenant => tenant.Id == tenantId, cancellationToken));
        Assert.IsTrue(await dbContext.Tenants.AnyAsync(tenant => tenant.Id == otherTenantId, cancellationToken));
        Assert.IsTrue(await dbContext.Users.AnyAsync(user => user.Id == ownerId, cancellationToken), "The admin's account went with the tenant.");
        Assert.IsTrue(await dbContext.AuditEntries.AnyAsync(entry => entry.Id == accountRowId, cancellationToken), "What the log says of a person's own account went with the tenant.");

        var row = await dbContext.AuditEntries.SingleAsync(entry => entry.ItemType == AuditItemType.Tenant && entry.ItemId == tenantId.ToString(), cancellationToken);
        Assert.AreEqual(AuditAction.Deleted, row.Action);
        Assert.IsNull(row.TenantId);

        Task RunJob() => server.RunRecurringJobNow(ClosedTenantsJobRunner.RecurringJobId, cancellationToken);
    }

    /// <summary>
    /// Every table with a TenantId is emptied of the tenant's rows. A new one fails here until it is added, with a row in
    /// <see cref="FillEveryTable"/>: whoever adds it decides whether its rows go with the tenant.
    /// </summary>
    [TestMethod]
    public async Task EveryTableWithATenantId_Should_BeNamedHere()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        string[] named =
        [
            "AppSetting", "AuditEntry", "OAuthAuthorizationCode", "Role", "TenantMembership", "UserClaim", "UserRole", "UserSession",
            //#if (signalR == true)
            "SupportRequest", "SystemPrompt",
            //#endif
            //#if (notification == true)
            "PushNotificationSubscription",
            //#endif
            //#if (module == "Admin" || module == "Sales")
            "Category", "Product", "ProductImage", "ProductRating", "ProductReview",
            //#endif
        ];

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var entityTypes = TenantClosing.GetTenantsEntityTypes(scope.ServiceProvider.GetRequiredService<AppDbContext>().Model).Select(type => type.ClrType.Name);

        Assert.AreEqual(string.Join(", ", named.Order(StringComparer.Ordinal)), string.Join(", ", entityTypes.Order(StringComparer.Ordinal)));
    }

    /// <summary>A row in each table the tenant's creation leaves empty. Returns the id of one about a person's own account.</summary>
    private static async Task<Guid> FillEveryTable(AppTestServer server, Guid tenantId, Guid ownerId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        await dbContext.AppSettings.AddAsync(new() { TenantId = tenantId, Key = "Identity:MaxInvitationsPerDay", Value = "5" }, cancellationToken);
        await dbContext.UserClaims.AddAsync(new() { TenantId = tenantId, UserId = ownerId, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Tenant_Invite }, cancellationToken);
        await dbContext.OAuthAuthorizationCodes.AddAsync(new() { TenantId = tenantId, UserId = ownerId, CodeHash = $"{Guid.NewGuid():N}", ClientId = "client", RedirectUri = "http://localhost", Resource = "http://localhost", Scope = "mcp", CodeChallenge = "challenge", ExpiresOn = now.ToUnixTimeSeconds() }, cancellationToken);
        //#if (signalR == true)
        await dbContext.SupportRequests.AddAsync(new() { TenantId = tenantId, UserId = ownerId, Code = "ABC-234", Summary = "Help", WebAppUrl = "http://localhost", CreatedOn = now }, cancellationToken);
        //#endif
        //#if (notification == true)
        await dbContext.PushNotificationSubscriptions.AddAsync(new() { TenantId = tenantId, DeviceId = $"{Guid.NewGuid():N}", Platform = "fcmV1", PushChannel = "channel", ExpirationTime = now.AddDays(1).ToUnixTimeSeconds() }, cancellationToken);
        //#endif
        //#if (module == "Admin" || module == "Sales")
        await dbContext.Categories.AddAsync(new()
        {
            TenantId = tenantId,
            Name = "Lamps",
            Color = "#ffffff",
            Products =
            [
                new()
                {
                    TenantId = tenantId,
                    Name = "Lamp",
                    CreatedOn = now,
                    Images = [new() { TenantId = tenantId }],
                    Ratings = [new() { TenantId = tenantId, RaterId = ownerId, UserId = ownerId, Stars = 5, CreatedOn = now }],
                    Reviews = [new() { TenantId = tenantId, UserId = ownerId, Rating = 5, Text = "Bright", CreatedOn = now }]
                }
            ]
        }, cancellationToken);
        //#endif

        var accountRow = dbContext.Audit(AuditAction.PasswordChanged, AuditItemType.Account, ownerId.ToString(), "Owner", ownerId);
        accountRow.TenantId = tenantId;

        await dbContext.SaveChangesAsync(cancellationToken);

        return accountRow.Id;
    }

    /// <summary>The tables with a TenantId that have rows of the tenant, or have none.</summary>
    private static async Task<string> TablesWithRowsOf(AppTestServer server, Guid tenantId, CancellationToken cancellationToken, bool hasRows)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        List<string> tables = [];

        foreach (var entityType in TenantClosing.GetTenantsEntityTypes(dbContext.Model))
        {
            var any = (Task<bool>)typeof(AClosedTenantTests).GetMethod(nameof(HasRows), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(entityType.ClrType).Invoke(null, [dbContext, tenantId, cancellationToken])!;

            if (await any == hasRows)
            {
                tables.Add(entityType.ClrType.Name);
            }
        }

        return string.Join(", ", tables);
    }

    private static Task<bool> HasRows<TEntity>(AppDbContext dbContext, Guid tenantId, CancellationToken cancellationToken)
        where TEntity : class
        => dbContext.Set<TEntity>().IgnoreQueryFilters().AnyAsync(row => EF.Property<Guid?>(row, nameof(ITenantAware.TenantId)) == tenantId, cancellationToken);

    private static async Task CloseInDatabase(AppTestServer server, Guid tenantId, DateTimeOffset deletionOn, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.Where(tenant => tenant.Id == tenantId)
            .ExecuteUpdateAsync(tenant => tenant.SetProperty(t => t.IsActive, false).SetProperty(t => t.DeletionOn, deletionOn), cancellationToken);
    }
}
