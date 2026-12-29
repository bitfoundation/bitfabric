using System.Reflection;
using Bit.Fabric.Server.Api.Features.AppSettings;
using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Features.Caching;
using Bit.Fabric.Server.Api.Features.Identity.OAuth.Models;
using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Projects.Models;
using Bit.Fabric.Server.Api.Features.PushNotification;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Server.Api.Infrastructure.Data.Configurations;
using Hangfire.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Bit.Fabric.Server.Api.Infrastructure.Data;

public partial class AppDbContext
    : IdentityDbContext<User, Role, Guid, UserClaim, UserRole, UserLogin, RoleClaim, UserToken>, IDataProtectionKeyContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
        ChangeTracker.Tracked += (_, e) => StampTenantId(e.Entry);
        ChangeTracker.StateChanged += (_, e) => StampTenantId(e.Entry);
    }

    public DbSet<UserSession> UserSessions { get; set; } = default!;

    public DbSet<Tenant> Tenants { get; set; } = default!;
    public DbSet<TenantMembership> TenantMemberships { get; set; } = default!;

    public DbSet<PushNotificationSubscription> PushNotificationSubscriptions { get; set; } = default!;

    public DbSet<WebAuthnCredential> WebAuthnCredential { get; set; } = default!;

    public DbSet<SystemPrompt> SystemPrompts { get; set; } = default!;
    public DbSet<SupportRequest> SupportRequests { get; set; } = default!;

    public DbSet<Attachment> Attachments { get; set; } = default!;

    /// <summary>The only state the OAuth authorization flow keeps.</summary>
    public DbSet<OAuthAuthorizationCode> OAuthAuthorizationCodes { get; set; } = default!;

    /// <summary>The OAuth half of a <see cref="UserSession"/>, for the few sessions an external application holds.</summary>
    public DbSet<OAuthGrant> OAuthGrants { get; set; } = default!;

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = default!;

    public DbSet<AppSetting> AppSettings { get; set; } = default!;

    public DbSet<PendingCachePurge> PendingCachePurges { get; set; } = default!;

    /// <summary>The teams' projects (See Project).</summary>
    public DbSet<Project> Projects { get; set; } = default!;

    /// <summary>The environments of projects bit Fabric watches, and what each round of checking them saw.</summary>
    public DbSet<ProjectMonitoring> Monitorings { get; set; } = default!;
    public DbSet<ProjectConnection> ProjectConnections { get; set; } = default!;
    public DbSet<ProjectProbe> ProjectProbes { get; set; } = default!;
    public DbSet<ProjectCheckPeriod> ProjectCheckPeriods { get; set; } = default!;
    public DbSet<ProjectStart> ProjectStarts { get; set; } = default!;
    public DbSet<ProjectRollup> ProjectRollups { get; set; } = default!;
    public DbSet<ProjectIncident> ProjectIncidents { get; set; } = default!;
    public DbSet<ProjectMaintenanceWindow> ProjectMaintenanceWindows { get; set; } = default!;
    public DbSet<ProjectAlertRoute> ProjectAlertRoutes { get; set; } = default!;
    public DbSet<ProjectAlert> ProjectAlerts { get; set; } = default!;
    public DbSet<StatusPage> StatusPages { get; set; } = default!;
    public DbSet<StatusComponent> StatusComponents { get; set; } = default!;
    public DbSet<StatusPageFollower> StatusPageFollowers { get; set; } = default!;
    public DbSet<ProjectSlaSettings> ProjectSlaSettings { get; set; } = default!;
    public DbSet<ProjectScan> ProjectScans { get; set; } = default!;
    public DbSet<ProjectScanFinding> ProjectScanFindings { get; set; } = default!;
    public DbSet<ProjectScanSettings> ProjectScanSettings { get; set; } = default!;
    public DbSet<ProjectScanFindingReport> ProjectScanFindingReports { get; set; } = default!;
    public DbSet<ProjectScansEmail> ProjectScansEmails { get; set; } = default!;

    /// <summary>The trials bit CLI asked for, and the licenses teams hold for their projects (See LicenseController).</summary>
    public DbSet<ProjectTrial> ProjectTrials { get; set; } = default!;
    public DbSet<IssuedLicense> IssuedLicenses { get; set; } = default!;

    /// <summary>The anonymous concerns of the AI evaluations of bit Fabric and the questions asked about it (See EvaluationRecorder).</summary>
    public DbSet<Features.Evaluation.Models.EvaluationConcern> EvaluationConcerns { get; set; } = default!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        if (IsEmbeddingEnabled)
        {
            modelBuilder.HasPostgresExtension("vector");
        }

        modelBuilder.OnHangfireModelCreating("jobs");

        modelBuilder.HasSequence<int>("ProductShortId")
            .StartsAt(10_051) // There are 50 products added by ProductConfiguration.cs
            .IncrementsBy(1);


        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ConfigureIdentityTableNames(modelBuilder);

        ConfigureTenantAwareEntities(modelBuilder);

        ConfigureConcurrencyToken(modelBuilder);

        ConfigureRowVersion(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        try
        {
            OnSavingChanges();

            RecordAuditEntries(async: false, CancellationToken.None).AsTask().GetAwaiter().GetResult();

#pragma warning disable NonAsyncEFCoreMethodsUsageAnalyzer
            return base.SaveChanges(acceptAllChangesOnSuccess);
#pragma warning restore NonAsyncEFCoreMethodsUsageAnalyzer
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException(nameof(AppStrings.UpdateConcurrencyException), exception);
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = new CancellationToken())
    {
        try
        {
            OnSavingChanges();

            await RecordAuditEntries(async: true, cancellationToken);

            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException(nameof(AppStrings.UpdateConcurrencyException), exception);
        }
    }

    private void OnSavingChanges()
    {
        ChangeTracker.DetectChanges();

        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.Properties.Any(p => p.Metadata.Name == "UpdatedAt"))
                entry.CurrentValues["UpdatedAt"] = this.GetService<TimeProvider>().GetUtcNow();
        }

        foreach (var entityEntry in ChangeTracker.Entries().Where(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            var versionProperty = entityEntry.Properties.FirstOrDefault(p => p.Metadata.Name == "Version");

            if (versionProperty is null || entityEntry.CurrentValues["Version"] is not long currentVersion)
                continue;

            // https://github.com/dotnet/efcore/issues/35443
            // The row is matched on the client supplied Version rather than on the value that was read from the
            // database, so a PUT carrying a stale Version is rejected with a ConflictException.
            entityEntry.OriginalValues["Version"] = currentVersion;

        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {

        configurationBuilder.Conventions.Add(_ => new PostgreSQLPrimaryKeySequentialGuidDefaultValueConvention());
        // PostgreSQL does not support DateTimeOffset with offset other than Utc.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<PostgresDateTimeOffsetConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<NullablePostgresDateTimeOffsetConverter>();


        configurationBuilder.Properties<decimal>().HavePrecision(18, 3);
        configurationBuilder.Properties<decimal?>().HavePrecision(18, 3);

        base.ConfigureConventions(configurationBuilder);
    }

    private TenantProvider tenantProvider => field ??= this.GetService<TenantProvider>();
    private Guid? CurrentTenantId => tenantProvider.GetCurrentTenantId();

    private void StampTenantId(EntityEntry entry)
    {
        if (entry is { State: EntityState.Added, Entity: ITenantAware { TenantId: var tenantId } } && tenantId == default)
        {
            entry.Property(nameof(ITenantAware.TenantId)).CurrentValue = CurrentTenantId
                ?? throw new InvalidOperationException($"A {entry.Entity.GetType().Name} was added without a team: assign its TenantId, or require AuthPolicies.TENANT_SELECTED.");
        }
    }

    /// <summary>
    /// While reads are protected by the following row level security global query filters, INSERTs/Creates get their
    /// TenantId stamped by <see cref="StampTenantId"/> as soon as they're added, when it is still default, resolved through TenantProvider.
    /// A request without a team reads none of these rows and can't add one.
    /// A controller only assigns it explicitly when the row belongs to a tenant other than the current one
    /// (See TenantController.Create as an example).
    /// </summary>
    private void ConfigureTenantAwareEntities(ModelBuilder modelBuilder)
    {
        // Read across tenants on purpose, so each of its queries names its tenant itself.
        Type[] readAcrossTenants = [typeof(TenantMembership)];

        var unmarked = modelBuilder.Model.GetEntityTypes().Select(et => et.ClrType)
            .FirstOrDefault(type => type.GetProperty(nameof(ITenantAware.TenantId))?.PropertyType == typeof(Guid)
                && typeof(ITenantAware).IsAssignableFrom(type) is false
                && readAcrossTenants.Contains(type) is false);

        if (unmarked is not null)
            throw new InvalidOperationException($"{unmarked.Name} has a TenantId but isn't {nameof(ITenantAware)}, so every tenant would read its rows.");

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(et => typeof(ITenantAware).IsAssignableFrom(et.ClrType)))
        {
            typeof(AppDbContext)
                .GetMethod(nameof(ConfigureTenantAwareEntity), BindingFlags.NonPublic | BindingFlags.Instance)!
                .MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
        }

        ConfigureTenantScopedForeignKeys(modelBuilder);
    }

    /// <summary>
    /// Adds TenantId to both sides of every foreign key between two tenant-aware entities, so the database rejects a reference to another tenant's row.
    /// </summary>
    private static void ConfigureTenantScopedForeignKeys(ModelBuilder modelBuilder)
    {
        var foreignKeys = modelBuilder.Model.GetEntityTypes()
            .Where(et => typeof(ITenantAware).IsAssignableFrom(et.ClrType))
            .SelectMany(et => et.GetDeclaredForeignKeys())
            .Where(fk => typeof(ITenantAware).IsAssignableFrom(fk.PrincipalEntityType.ClrType)
                && fk.Properties.All(p => p.Name != nameof(ITenantAware.TenantId)))
            .ToArray();

        foreach (var foreignKey in foreignKeys)
        {
            var principal = foreignKey.PrincipalEntityType;
            IMutableProperty[] principalKeyProperties = [principal.FindProperty(nameof(ITenantAware.TenantId))!, .. foreignKey.PrincipalKey.Properties];
            var principalKey = principal.FindKey(principalKeyProperties) ?? principal.AddKey(principalKeyProperties);

            foreignKey.SetProperties([foreignKey.DeclaringEntityType.FindProperty(nameof(ITenantAware.TenantId))!, .. foreignKey.Properties], principalKey);
        }
    }

    private void ConfigureTenantAwareEntity<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantAware
    {
        // Referencing CurrentTenantId (an AppDbContext's instance property) makes EF Core evaluate the filter per context instance.
        // Named, as EF Core keeps one unnamed filter: an entity's own one has to be named too, or the app doesn't start.
        modelBuilder.Entity<TEntity>().HasQueryFilter("Tenant", x => x.TenantId == CurrentTenantId);

        modelBuilder.Entity<TEntity>()
            .HasOne(x => x.Tenant)
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    private void ConfigureIdentityTableNames(ModelBuilder builder)
    {
        builder.Entity<User>()
            .ToTable("Users");

        builder.Entity<Role>()
            .ToTable("Roles");

        builder.Entity<UserRole>()
            .ToTable("UserRoles");

        builder.Entity<RoleClaim>()
            .ToTable("RoleClaims");

        builder.Entity<UserClaim>()
            .ToTable("UserClaims");

        builder.Entity<UserLogin>()
            .ToTable("UserLogins");

        builder.Entity<UserToken>()
            .ToTable("UserTokens");
    }

    private void ConfigureConcurrencyToken(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {

            foreach (var property in entityType.GetProperties()
                .Where(p => p.Name is "Version" && p.PropertyInfo?.PropertyType == typeof(long)))
            {
                var builder = new PropertyBuilder(property);
                builder.IsConcurrencyToken();
            }
        }
    }

    private void ConfigureRowVersion(ModelBuilder modelBuilder)
    {

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {

            foreach (var property in entityType.GetProperties()
                .Where(p => p.Name is "Version" && p.PropertyInfo?.PropertyType == typeof(long)))
            {
                var builder = new PropertyBuilder(property);

                builder.IsRowVersion();

                builder.HasConversion<uint>();
            }
        }
    }

    public static readonly bool IsEmbeddingEnabled = false;
}
