using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Projects.Models;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Tests.Features.Tenants;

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
    [TestMethod, DoNotParallelize] // The job takes care of every closed tenant in the database, whichever test closed it.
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

        Assert.AreEqual(nameof(IssuedLicense), await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: false), "This test leaves these tables empty, so it doesn't show that a deletion empties them.");

        await CloseInDatabase(server, tenantId, DateTimeOffset.UtcNow.AddDays(2), cancellationToken);
        await RunJob();
        await RunJob();

        Assert.HasCount(1, server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Where(e => e.Kind is CapturedEmailKind.TenantDeletionReminder && e.IsTo(ownerEmail)), "The admin wasn't reminded once.");
        Assert.AreEqual(nameof(IssuedLicense), await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: false), "Something was deleted before its time.");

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

    /// <summary>A license's record outlives its team, with the project it is for and the team's name, and nobody can enter that team.</summary>
    [TestMethod, DoNotParallelize]
    public async Task ADeletedTeamsLicense_Should_KeepItsRecord()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);
        await FillEveryTable(server, tenantId, ownerId, cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        IssuedLicense license = new() { TenantId = tenantId, IssuedByUserId = ownerId, Plan = "free", FirstCommit = "commit", IssuedOn = now, ExpiresOn = now.AddYears(1), Document = "document", Project = new() { TenantId = tenantId, Name = "Licensed", CreatedOn = now } };
        await dbContext.IssuedLicenses.AddAsync(license, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();

        await CloseInDatabase(server, tenantId, now.AddMinutes(-1), cancellationToken);
        await server.RunRecurringJobNow(ClosedTenantsJobRunner.RecurringJobId, cancellationToken);

        Assert.AreEqual("IssuedLicense, Project", await TablesWithRowsOf(server, tenantId, cancellationToken, hasRows: true));
        Assert.AreEqual("Licensed", await dbContext.Projects.IgnoreQueryFilters().Where(project => project.TenantId == tenantId).Select(project => project.Name).SingleAsync(cancellationToken));

        var tenant = await dbContext.Tenants.SingleAsync(tenant => tenant.Id == tenantId, cancellationToken);
        Assert.IsFalse(tenant.IsActive);
        Assert.IsNull(tenant.DeletionOn, "The next run would delete it again, and its admins could open it.");
        Assert.IsTrue(await dbContext.AuditEntries.AnyAsync(entry => entry.ItemType == AuditItemType.Tenant && entry.Action == AuditAction.Deleted && entry.ItemId == tenantId.ToString() && entry.TenantId == null, cancellationToken));
        Assert.DoesNotContain(listed => listed.Id == tenantId, await ownerClient.GetController<IUserController>().GetTenants(cancellationToken));
    }

    /// <summary>
    /// Every table with a TenantId is emptied of the tenant's rows, but its licenses'. A new one fails here until it is added, with a row in
    /// <see cref="FillEveryTable"/>: whoever adds it decides whether its rows go with the tenant.
    /// </summary>
    [TestMethod]
    public async Task EveryTableWithATenantId_Should_BeNamedHere()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        string[] named =
        [
            "AppSetting", "AuditEntry", "IssuedLicense", "OAuthAuthorizationCode", "Role", "TenantMembership", "UserClaim", "UserRole", "UserSession",
            "Project", "ProjectAlert", "ProjectAlertRoute", "ProjectCheckPeriod", "ProjectConnection", "ProjectIncident", "ProjectMaintenanceWindow",
            "ProjectMonitoring", "ProjectProbe", "ProjectRollup", "ProjectScan", "ProjectScanFinding", "ProjectScanFindingReport", "ProjectScanSettings",
            "ProjectScansEmail", "ProjectSlaSettings", "ProjectStart", "StatusComponent", "StatusPage"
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
        ProjectMonitoring monitoring = new() { Id = Guid.NewGuid(), TenantId = tenantId, Environment = "Production", Address = "https://customer.example", ServerAddress = "https://customer.example", Name = "Shop", ConnectionStatus = ProjectConnectionStatus.Disconnected, CreatedOn = now };
        await dbContext.Projects.AddAsync(new() { TenantId = tenantId, Name = "Shop", CreatedOn = now, Monitorings = [monitoring] }, cancellationToken);
        ProjectIncident incident = new() { TenantId = tenantId, Monitoring = monitoring, StartedAt = now };
        await dbContext.ProjectIncidents.AddAsync(incident, cancellationToken);
        await dbContext.ProjectAlerts.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, Incident = incident, SentAt = now }, cancellationToken);
        await dbContext.ProjectAlertRoutes.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, UserId = ownerId, Culture = "en-US" }, cancellationToken);
        await dbContext.ProjectCheckPeriods.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, CheckKey = "report", StartedAt = now }, cancellationToken);
        await dbContext.ProjectConnections.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, Issuer = "https://customer.example", TokenEndpoint = "https://customer.example/token", Resource = "https://customer.example/bitfabric", Scopes = "bitfabric", ClientId = "client", ProtectedAccessToken = "token", ConnectedOn = now }, cancellationToken);
        await dbContext.ProjectMaintenanceWindows.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, Title = "Move", StartsAt = now, EndsAt = now.AddHours(1) }, cancellationToken);
        await dbContext.ProjectProbes.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, At = now, Region = "home" }, cancellationToken);
        await dbContext.ProjectRollups.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, BucketStart = now, Region = "home", CheckKey = "report" }, cancellationToken);
        await dbContext.ProjectScans.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, RequestedAt = now, FinishedAt = now, Findings = [new() { TenantId = tenantId, Key = "finding" }] }, cancellationToken);
        await dbContext.ProjectScanFindingReports.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, FindingId = Guid.NewGuid(), FindingKey = "finding", ReportedAt = now }, cancellationToken);
        await dbContext.ProjectScanSettings.AddAsync(new() { TenantId = tenantId, MonitoringId = monitoring.Id }, cancellationToken);
        await dbContext.ProjectScansEmails.AddAsync(new() { TenantId = tenantId, UserId = ownerId, WeekOf = DateOnly.FromDateTime(now.UtcDateTime), SentAt = now }, cancellationToken);
        await dbContext.ProjectSlaSettings.AddAsync(new() { TenantId = tenantId, MonitoringId = monitoring.Id, TargetPercent = 99.9 }, cancellationToken);
        await dbContext.ProjectStarts.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, At = now, ApplicationVersion = "1.0" }, cancellationToken);
        await dbContext.StatusPages.AddAsync(new() { TenantId = tenantId, Monitoring = monitoring, Slug = $"s{Guid.NewGuid():N}", Components = [new() { TenantId = tenantId }] }, cancellationToken);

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

        return string.Join(", ", tables.Order(StringComparer.Ordinal));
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
