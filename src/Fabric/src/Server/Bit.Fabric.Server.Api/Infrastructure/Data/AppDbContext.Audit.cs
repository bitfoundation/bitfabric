using System.Reflection;
using Bit.Fabric.Server.Api.Features.Audit;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Audit;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bit.Fabric.Server.Api.Infrastructure.Data;

/// <summary>
/// The activity log's rows, written in the same SaveChanges as the change they record (See bitfabric-internal/specs/audit-log.md): one for
/// each added, changed or deleted <see cref="IAuditable"/>, one for each feature, quota or membership granted or taken
/// away, and those a caller adds with <see cref="Audit"/>, such as a sign-in.
/// </summary>
public partial class AppDbContext
{
    public DbSet<AuditEntry> AuditEntries { get; set; } = default!;

    private AuditActor auditActor => field ??= this.GetService<AuditActor>();

    private static readonly HashSet<string> neverAudited = ["Version", "UpdatedAt", "ConcurrencyStamp", "SecurityStamp"];

    /// <summary>What a row shows for a secret's value, so it reads as changed without giving the value away.</summary>
    public const string SecretValue = "••••••";

    /// <summary>Adds a row for what isn't a change of an entity, such as a sign-in or an ended session. The next SaveChanges saves it.</summary>
    public AuditEntry Audit(AuditAction action, AuditItemType itemType, string? itemId, string? itemTitle, Guid? aboutUserId = null, IEnumerable<AuditChangeDto>? changes = null)
    {
        var row = NewAuditEntry(action, itemType, itemId, itemTitle, aboutUserId, changes);
        Entry(row).State = EntityState.Added;
        return row;
    }

    /// <summary>
    /// A row for a change SaveChanges doesn't see, such as one made with ExecuteUpdate, each value formatted as a recorded
    /// change's; null when no value changed. The next SaveChanges saves it.
    /// </summary>
    public AuditEntry? AuditChanged(AuditAction action, AuditItemType itemType, Guid itemId, string? itemTitle, params IEnumerable<(string Field, object? Before, object? After)> fields)
    {
        List<AuditChangeDto> changes = [.. fields.Select(field => new AuditChangeDto(field.Field, Format(field.Before), Format(field.After))).Where(change => change.Before != change.After)];

        return changes is [] ? null : Audit(action, itemType, itemId.ToString(), itemTitle, changes: changes);
    }

    /// <summary>A row about the user's own account, such as a changed password. Nobody is signed in to reset one, and that is the account's owner.</summary>
    public AuditEntry AuditAccount(AuditAction action, User user, IEnumerable<AuditChangeDto>? changes = null)
    {
        var row = Audit(action, AuditItemType.Account, user.Id.ToString(), user.DisplayName, user.Id, changes);

        if (auditActor.IsAnonymousRequest)
            row.UserId = user.Id;

        return row;
    }

    /// <summary>The next SaveChanges deletes them, each with its row in the activity log.</summary>
    public async Task<List<UserSession>> RemoveSessions(IQueryable<UserSession> query, CancellationToken cancellationToken)
    {
        var userSessions = await query.ToListAsync(cancellationToken);

        foreach (var userSession in userSessions)
        {
            UserSessions.Remove(userSession);
            await AuditSessionRevoked(userSession, cancellationToken);
        }

        return userSessions;
    }

    /// <summary>A session ended from a sessions list, the user's own or by an admin, or by a change of the account. Signing out writes no row.</summary>
    public async Task AuditSessionRevoked(UserSession session, CancellationToken cancellationToken)
    {
        var owner = await FindForAudit<User>(session.UserId, async: true, cancellationToken);
        var device = string.Join(" · ", new[] { session.DeviceInfo, session.IP }.Where(value => string.IsNullOrWhiteSpace(value) is false));

        var row = Audit(AuditAction.SessionRevoked, AuditItemType.Account, session.UserId.ToString(), owner?.DisplayName, session.UserId, [new("Session", device, null)]);
        // The session's team: one ended from another team's list belongs in the log of the team it was signed into.
        row.TenantId = session.TenantId;

        // As in AuditAccount, a password reset is its owner's.
        if (auditActor.IsAnonymousRequest)
            row.UserId = session.UserId;
    }

    private AuditEntry NewAuditEntry(AuditAction action, AuditItemType itemType, string? itemId, string? itemTitle, Guid? aboutUserId, IEnumerable<AuditChangeDto>? changes)
    {
        return new()
        {
            Id = Guid.CreateSequentialGuid(),
            At = this.GetService<TimeProvider>().GetUtcNow(),
            UserId = auditActor.UserId,
            TenantId = auditActor.TenantId,
            Action = action,
            ItemType = itemType,
            ItemId = itemId,
            ItemTitle = Truncate(itemTitle, 256),
            AboutUserId = aboutUserId,
            Changes = changes?.ToList() ?? [],
            Device = auditActor.Device,
            Ip = auditActor.Ip
        };
    }

    private async ValueTask RecordAuditEntries(bool async, CancellationToken cancellationToken)
    {
        // A save that failed, or whose transaction is replayed, comes back with the rows it recorded still added.
        foreach (var earlier in ChangeTracker.Entries<AuditEntry>().Where(e => e.State is EntityState.Added && e.Entity.Recorded).ToList())
        {
            earlier.State = EntityState.Detached;
        }

        // An id the database makes arrives only after the rows are written, so a new item gets its id here.
        foreach (var key in ChangeTracker.Entries().Where(e => e is { State: EntityState.Added, Entity: IAuditable }).SelectMany(e => e.Properties)
                     .Where(p => p.IsTemporary && p.Metadata.IsPrimaryKey() && p.Metadata.ClrType == typeof(Guid)).ToList())
        {
            key.CurrentValue = Guid.CreateSequentialGuid();
            key.IsTemporary = false;
        }

        List<AuditEntry> rows = [];
        HashSet<(Guid TenantId, Guid UserId)>? joined = null;
        Dictionary<(AuditItemType Type, Guid Owner, AuditAction Action), AuditEntry> grants = [];

        // An item whose JSON column alone changed, such as a status page component's name, stays Unchanged itself.
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                                                                 || (e is { State: EntityState.Unchanged, Entity: IAuditable } && OwnedNavigations(e.Metadata).Any())).ToList())
        {
            switch (entry.Entity)
            {
                case AuditEntry when entry.State is not EntityState.Added:
                    throw new InvalidOperationException("A row of the activity log can't be changed or deleted.");
                case AuditEntry:
                    break;
                // Who erased an account, and nothing of the account. None when its owner or the app erased it.
                case User erased when entry.State is EntityState.Deleted:
                    if (auditActor.UserId is { } actorId && actorId != erased.Id)
                        rows.Add(NewAuditEntry(AuditAction.Deleted, AuditItemType.User, erased.Id.ToString(), itemTitle: null, aboutUserId: erased.Id, changes: null));
                    break;
                // Only an invitation makes an account for somebody else, and it has a row of its own (See TenantController.InviteUser).
                case User when entry.State is EntityState.Added && auditActor.UserId is not null:
                    break;
                case IAuditable auditable:
                    if (await RecordChange(entry, auditable, async, cancellationToken) is { } row)
                        rows.Add(row);
                    break;
                case UserClaim claim when entry.State is not EntityState.Modified:
                    var user = await FindForAudit<User>(claim.UserId, async, cancellationToken);
                    RecordClaim(grants, entry.State, AuditItemType.User, claim.UserId, user?.DisplayName, claim.ClaimType, claim.ClaimValue, aboutUserId: claim.UserId, tenantId: claim.TenantId);
                    break;
                case RoleClaim claim when entry.State is not EntityState.Modified:
                    var role = claim.Role ?? await FindForAudit<Role>(claim.RoleId, async, cancellationToken);
                    RecordClaim(grants, entry.State, AuditItemType.UserGroup, claim.RoleId, role?.Name, claim.ClaimType, claim.ClaimValue, aboutUserId: null, tenantId: role?.TenantId);
                    break;
                case UserRole userRole when entry.State is not EntityState.Modified:
                    // The groups an open invitation comes with: the log names nobody who hasn't joined.
                    if (userRole.TenantId is { } groupTenantId && (joined ??= await FindJoined(async, cancellationToken)).Contains((groupTenantId, userRole.UserId)) is false)
                        break;
                    var group = userRole.Role ?? await FindForAudit<Role>(userRole.RoleId, async, cancellationToken);
                    var member = userRole.User ?? await FindForAudit<User>(userRole.UserId, async, cancellationToken);
                    rows.Add(MembershipRow(entry.State, AuditItemType.UserGroup, userRole.RoleId, group?.Name, userRole.UserId, member?.DisplayName, tenantId: userRole.TenantId));
                    break;
                // Only joining and leaving: an invitation has rows of its own, and leaving keeps the membership without AcceptedOn.
                case TenantMembership membership when HadJoined(entry) != HasJoined(entry):
                    var tenant = await FindForAudit<Tenant>(membership.TenantId, async, cancellationToken);
                    var tenantMember = await FindForAudit<User>(membership.UserId, async, cancellationToken);
                    var membershipRow = MembershipRow(HasJoined(entry) ? EntityState.Added : EntityState.Deleted, AuditItemType.Tenant, membership.TenantId, tenant?.Title ?? tenant?.Name,
                        membership.UserId, tenantMember?.DisplayName, tenantId: membership.TenantId);

                    // They join by renewing their session, which a request without a valid token does too.
                    if (auditActor.IsAnonymousRequest)
                        membershipRow.UserId = membership.UserId;

                    rows.Add(membershipRow);
                    break;
            }
        }

        foreach (var row in rows.Concat(grants.Values))
        {
            row.Recorded = true;
            Entry(row).State = EntityState.Added;
        }
    }

    private async ValueTask<AuditEntry?> RecordChange(EntityEntry entry, IAuditable auditable, bool async, CancellationToken cancellationToken)
    {
        var audited = auditable.AuditedProperties;

        List<AuditChangeDto> changes = [];

        foreach (var property in entry.Properties)
        {
            var metadata = property.Metadata;

            if (metadata.IsPrimaryKey() || metadata.IsShadowProperty() || neverAudited.Contains(metadata.Name)
                || (audited is not null && audited.Contains(metadata.Name) is false)
                || metadata.PropertyInfo?.IsDefined(typeof(NotAuditedAttribute), inherit: true) is true
                || IsRecordable(metadata.ClrType) is false)
                continue;

            if (metadata.Name is nameof(ITenantAware.TenantId))
                continue;

            var before = entry.State is EntityState.Added ? null : property.OriginalValue;
            var after = entry.State is EntityState.Deleted ? null : property.CurrentValue;

            if (entry.State is EntityState.Modified or EntityState.Unchanged && (property.IsModified is false || Format(before) == Format(after)))
                continue;

            if (before is null && after is null)
                continue;

            var field = metadata.Name;

            if (metadata.GetContainingForeignKeys().FirstOrDefault() is { } foreignKey && typeof(IAuditable).IsAssignableFrom(foreignKey.PrincipalEntityType.ClrType))
            {
                field = foreignKey.DependentToPrincipal?.Name ?? field;
                before = before is null ? null : (await FindAuditable(foreignKey.PrincipalEntityType.ClrType, before, async, cancellationToken))?.AuditTitle ?? before;
                after = after is null ? null : (await FindAuditable(foreignKey.PrincipalEntityType.ClrType, after, async, cancellationToken))?.AuditTitle ?? after;
            }

            if (metadata.PropertyInfo?.IsDefined(typeof(AuditSecretAttribute), inherit: true) is true)
            {
                changes.Add(new(field, before is null ? null : SecretValue, after is null ? null : SecretValue));
                continue;
            }

            changes.Add(new(field, Format(before, metadata.GetMaxLength()), Format(after, metadata.GetMaxLength())));
        }

        foreach (var navigation in OwnedNavigations(entry.Metadata))
        {
            if ((audited is not null && audited.Contains(navigation.Name) is false)
                || navigation.PropertyInfo?.IsDefined(typeof(NotAuditedAttribute), inherit: true) is true)
                continue;

            var before = entry.State is EntityState.Added ? null : FormatOwnedBefore(entry, navigation);
            var after = entry.State is EntityState.Deleted ? null : FormatOwned(navigation, entry.Navigation(navigation.Name).CurrentValue);

            if (before != after)
            {
                changes.Add(new(navigation.Name, before, after));
            }
        }

        if (entry.State is EntityState.Modified or EntityState.Unchanged && changes.Count == 0)
            return null;

        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Updated
        };

        var key = entry.Metadata.FindPrimaryKey()?.Properties.Select(p => entry.Property(p.Name).CurrentValue).FirstOrDefault();

        var row = NewAuditEntry(action, auditable.AuditItemType, auditable.AuditItemId ?? Format(key), auditable.AuditTitle, auditable.AuditAboutUserId, changes);

        if (auditActor.IsAnonymousRequest)
            row.UserId = auditable.AuditAboutUserId;

        row.TenantId = entry.Entity switch
        {
            Tenant when entry.State is EntityState.Deleted => null, // Nobody is left in it to read its log.
            Tenant tenant => tenant.Id,
            _ when entry.Metadata.FindProperty(nameof(ITenantAware.TenantId)) is not null => entry.Property(nameof(ITenantAware.TenantId)).CurrentValue as Guid?,
            _ => row.TenantId
        };

        return row;
    }

    /// <summary>Features are granted and taken away one by one, so their rows are one for each owner; a quota is a value that changes.</summary>
    private void RecordClaim(Dictionary<(AuditItemType, Guid, AuditAction), AuditEntry> grants, EntityState state, AuditItemType ownerType, Guid ownerId, string? ownerTitle,
        string? claimType, string? claimValue, Guid? aboutUserId, Guid? tenantId)
    {
        AuditAction action;
        AuditChangeDto change;

        if (claimType is AppClaimTypes.FEATURES)
        {
            var feature = AppFeatures.GetGlobalAdminFeatures().FirstOrDefault(f => f.Value == claimValue).Name ?? claimValue;
            action = state is EntityState.Added ? AuditAction.FeatureGranted : AuditAction.FeatureRevoked;
            change = state is EntityState.Added ? new("Feature", null, feature) : new("Feature", feature, null);
        }
        else if (AppQuotas.Find(claimType) is { } quota)
        {
            action = AuditAction.QuotaChanged;
            change = state is EntityState.Added ? new(quota.Name, null, claimValue) : new(quota.Name, claimValue, null);
        }
        else
        {
            return;
        }

        if (grants.TryGetValue((ownerType, ownerId, action), out var row) is false)
        {
            grants[(ownerType, ownerId, action)] = row = NewAuditEntry(action, ownerType, ownerId.ToString(), ownerTitle, aboutUserId, []);
            row.TenantId = tenantId;
        }

        if (action is AuditAction.QuotaChanged && row.Changes.FindIndex(c => c.Field == change.Field) is var index and >= 0)
        {
            var existing = row.Changes[index];
            row.Changes[index] = new(change.Field, existing.Before ?? change.Before, existing.After ?? change.After);
            return;
        }

        row.Changes.Add(change);
    }

    private AuditEntry MembershipRow(EntityState state, AuditItemType itemType, Guid itemId, string? itemTitle, Guid userId, string? userTitle, Guid? tenantId)
    {
        var added = state is EntityState.Added;
        var row = NewAuditEntry(added ? AuditAction.MemberAdded : AuditAction.MemberRemoved, itemType, itemId.ToString(), itemTitle, userId,
            [added ? new("Member", null, userTitle) : new("Member", userTitle, null)]);
        row.TenantId = tenantId;
        return row;
    }

    private static bool HadJoined(EntityEntry membership)
        => membership.State is not EntityState.Added && membership.Property(nameof(TenantMembership.AcceptedOn)).OriginalValue is not null;

    private static bool HasJoined(EntityEntry membership)
        => membership.State is not EntityState.Deleted && membership.Property(nameof(TenantMembership.AcceptedOn)).CurrentValue is not null;

    /// <summary>Of the users being put in a tenant's group or taken out of it, those in that tenant before or after the changes being saved.</summary>
    private async ValueTask<HashSet<(Guid TenantId, Guid UserId)>> FindJoined(bool async, CancellationToken cancellationToken)
    {
        var changed = ChangeTracker.Entries<UserRole>().Where(e => e.State is EntityState.Added or EntityState.Deleted && e.Entity.TenantId is not null).Select(e => e.Entity).ToList();
        var tenantIds = changed.Select(ur => ur.TenantId!.Value).Distinct().ToArray();
        var userIds = changed.Select(ur => ur.UserId).Distinct().ToArray();

        var query = TenantMemberships.Where(tm => tenantIds.Contains(tm.TenantId) && userIds.Contains(tm.UserId) && tm.AcceptedOn != null).Select(tm => new { tm.TenantId, tm.UserId });

#pragma warning disable NonAsyncEFCoreMethodsUsageAnalyzer // for the synchronous SaveChanges
        var saved = async ? await query.ToListAsync(cancellationToken) : query.ToList();
#pragma warning restore NonAsyncEFCoreMethodsUsageAnalyzer

        return [.. saved.Select(tm => (tm.TenantId, tm.UserId)),
                .. ChangeTracker.Entries<TenantMembership>().Where(HasJoined).Select(e => (e.Entity.TenantId, e.Entity.UserId))];
    }

    /// <summary>
    /// The tracked entity, or else the saved one past the query filters: a background job has no tenant for them to read,
    /// and a deleted item's name still belongs on its rows.
    /// </summary>
    private async ValueTask<TEntity?> FindForAudit<TEntity>(Guid id, bool async, CancellationToken cancellationToken)
        where TEntity : class
    {
        var set = Set<TEntity>();

        if (set.Local.FindEntry(id) is { } tracked)
            return tracked.Entity;

        var keyName = Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties.Single().Name;
        var query = set.IgnoreQueryFilters().AsNoTracking().Where(e => EF.Property<Guid>(e, keyName) == id);

#pragma warning disable NonAsyncEFCoreMethodsUsageAnalyzer // for the synchronous SaveChanges
        return async ? await query.FirstOrDefaultAsync(cancellationToken) : query.FirstOrDefault();
#pragma warning restore NonAsyncEFCoreMethodsUsageAnalyzer
    }

    private static readonly MethodInfo findAuditableOfMethod = typeof(AppDbContext).GetMethod(nameof(FindAuditableOf), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private async ValueTask<IAuditable?> FindAuditable(Type entityType, object key, bool async, CancellationToken cancellationToken)
    {
        if (key is not Guid id)
            return null;

        return await (Task<IAuditable?>)findAuditableOfMethod.MakeGenericMethod(entityType).Invoke(this, [id, async, cancellationToken])!;
    }

    private async Task<IAuditable?> FindAuditableOf<TEntity>(Guid id, bool async, CancellationToken cancellationToken)
        where TEntity : class => await FindForAudit<TEntity>(id, async, cancellationToken) as IAuditable;

    private static bool IsRecordable(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type.IsArray)
            return IsRecordable(type.GetElementType()!);

        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
            || type == typeof(DateTimeOffset) || type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan);
    }

    /// <summary>A text is kept whole up to its column's length, so a long one reads in full before and after; one with no limit up to 4,096 characters.</summary>
    private static string? Format(object? value, int? maxLength = null) => value switch
    {
        null => null,
        string text => Truncate(text, maxLength ?? 4096),
        bool flag => flag ? "true" : "false",
        decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
        DateTimeOffset { TimeOfDay.Ticks: 0 } date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset moment => moment.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        Array items => Truncate(string.Join(", ", items.Cast<object?>().Select(item => Format(item))), maxLength ?? 4096),
        _ => value.ToString()
    };

    /// <summary>The lists and objects an item keeps in a JSON column of its own row, such as a component's name in each language.</summary>
    private static IEnumerable<INavigation> OwnedNavigations(IEntityType entityType)
        => entityType.GetNavigations().Where(navigation => navigation.ForeignKey.IsOwnership && navigation.IsOnDependent is false);

    /// <summary>Each owned item's values in a line, such as "en-US: Sign-in; fa-IR: ورود"; null for none.</summary>
    private static string? FormatOwned(INavigation navigation, object? value)
    {
        var properties = navigation.TargetEntityType.GetProperties().Where(p => p.IsShadowProperty() is false && IsRecordable(p.ClrType)).ToArray();
        object[] items = value switch { null => [], System.Collections.IEnumerable list => [.. list.Cast<object>()], _ => [value] };

        return FormatOwnedItems(items.Select(item => properties.Select(p => p.GetGetter().GetClrValue(item))));
    }

    /// <summary>What the item held before: its owned items as they were read, in their order, those taken out of the list since included.</summary>
    private string? FormatOwnedBefore(EntityEntry owner, INavigation navigation)
    {
        object?[] ownerKey = [.. owner.Metadata.FindPrimaryKey()!.Properties.Select(p => owner.Property(p.Name).OriginalValue)];
        var foreignKey = navigation.ForeignKey.Properties;
        var ordinal = navigation.TargetEntityType.FindPrimaryKey()!.Properties.Except(foreignKey).FirstOrDefault();
        var properties = navigation.TargetEntityType.GetProperties().Where(p => p.IsShadowProperty() is false && IsRecordable(p.ClrType)).ToArray();

        var items = ChangeTracker.Entries()
            .Where(e => e.Metadata == navigation.TargetEntityType && e.State is not EntityState.Added
                        && foreignKey.Select(p => e.Property(p.Name).OriginalValue).SequenceEqual(ownerKey))
            .OrderBy(e => ordinal is null ? 0 : e.Property(ordinal.Name).OriginalValue)
            .Select(e => properties.Select(p => e.Property(p.Name).OriginalValue));

        return FormatOwnedItems(items);
    }

    private static string? FormatOwnedItems(IEnumerable<IEnumerable<object?>> items)
    {
        string[] lines = [.. items.Select(values => string.Join(": ", values.Select(value => Format(value)).Where(text => string.IsNullOrEmpty(text) is false)))];

        return lines.Length is 0 ? null : Truncate(string.Join("; ", lines), 4096);
    }

    private static string? Truncate(string? text, int length) => text is null || text.Length <= length ? text : $"{text[..(length - 1)]}…";
}
