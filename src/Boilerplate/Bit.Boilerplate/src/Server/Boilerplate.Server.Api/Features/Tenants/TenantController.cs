//+:cnd:noEmit
using Microsoft.AspNetCore.RateLimiting;
using Boilerplate.Server.Api.Infrastructure.RequestPipeline;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
//#if (signalR == true)
using Boilerplate.Shared.Features.Chatbot;
//#endif

namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// Manages the tenant the user is currently signed into (See <see cref="TenantManagementController"/> for global admin's tenants management).
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class TenantController : AppControllerBase, ITenantController
{
    [AutoInject] private PhoneService phoneService = default!;
    [AutoInject] private UserManager<User> userManager = default!;
    [AutoInject] private IdentityEmailService emailService = default!;
    [AutoInject] private TenantClosing tenantClosing = default!;
    [AutoInject] private TenantDomains tenantDomains = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;

    [HttpGet]
    public async Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        if (tenantId is null)
            return null;

        var tenant = await DbContext.Tenants.Where(t => t.Id == tenantId).Project().FirstOrDefaultAsync(cancellationToken);

        if (tenant is not null && tenant.Id != TenantConfiguration.FallbackTenantId && await MayClose(tenant.Id, cancellationToken))
        {
            tenant.ClosingDays = (int)AppSettings.Identity.TenantClosingPeriod.TotalDays;
        }

        return tenant;
    }

    /// <summary>
    /// <inheritdoc cref="ITenantController.GetProfile"/>
    /// Kept by the shared caches alone: a browser's copy couldn't be purged (See ResponseCacheService.SaveAndPurgeTenant).
    /// </summary>
    [HttpGet, AllowAnonymous]
    [AppResponseCache(SharedMaxAge = 60 * 5, UserAgnostic = true)]
    public async Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken)
    {
        var tenantId = TenantProvider.GetCurrentTenantId();

        var profile = await DbContext.Tenants.Where(t => t.Id == tenantId)
            .Select(t => new TenantProfileDto { Id = t.Id, LogoId = t.LogoId, AccentColor = t.AccentColor })
            .FirstOrDefaultAsync(cancellationToken) ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        profile.FeatureSwitches = AppSettings.FeatureSwitches;
        //#if (signalR == true)
        profile.AssistantName = AppSettings.AssistantName;
        //#endif

        return profile;
    }

    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> Create(TenantDto dto, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var maxTenants = User.GetQuota(AppQuotas.MaxTenants) ?? AppSettings.Identity.MaxTenantsCount;

        if (maxTenants is not AppQuotas.UNLIMITED
            && await DbContext.UserRoles.CountAsync(ur => ur.UserId == userId && ur.Role!.Name == AppRoles.TenantAdmin, cancellationToken) >= maxTenants)
            throw new BadRequestException(Localizer[nameof(AppStrings.MaxTenantsReached), maxTenants]);

        var tenantToAdd = dto.Map();
        tenantToAdd.Id = Guid.CreateSequentialGuid();
        tenantToAdd.IsActive = true;

        await DbContext.Tenants.AddAsync(tenantToAdd, cancellationToken);

        await Validate(tenantToAdd, cancellationToken);

        // Each tenant gets its own roles, and the user that has created the tenant becomes its first tenant admin.
        var tenantAdminRole = new Role
        {
            Id = Guid.CreateSequentialGuid(),
            Name = AppRoles.TenantAdmin,
            NormalizedName = AppRoles.TenantAdmin.ToUpperInvariant(),
            TenantId = tenantToAdd.Id,
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        await DbContext.Roles.AddAsync(tenantAdminRole, cancellationToken);

        await DbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = tenantAdminRole.Id, TenantId = tenantToAdd.Id }, cancellationToken);

        var membersRole = new Role
        {
            Id = Guid.CreateSequentialGuid(),
            Name = AppRoles.Members,
            NormalizedName = AppRoles.Members.ToUpperInvariant(),
            TenantId = tenantToAdd.Id,
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        await DbContext.Roles.AddAsync(membersRole, cancellationToken);

        foreach (var feature in AppFeatures.GetMembersFeatures())
        {
            await DbContext.RoleClaims.AddAsync(new()
            {
                RoleId = membersRole.Id,
                ClaimType = AppClaimTypes.FEATURES,
                ClaimValue = feature.Value
            }, cancellationToken);
        }

        // The value of AcceptedOn is set upfront for the user who has created the tenant.
        await DbContext.TenantMemberships.AddAsync(new()
        {
            TenantId = tenantToAdd.Id,
            UserId = userId,
            AcceptedOn = TimeProvider.GetUtcNow()
        }, cancellationToken);

        //#if (signalR == true)
        // Each new tenant gets the default system prompts upon creation.
        await DbContext.SystemPrompts.AddRangeAsync([
            new() { PromptKind = PromptKind.Support, Markdown = SystemPromptConfiguration.GetInitialSystemPromptMarkdown(), TenantId = tenantToAdd.Id },
            //#if (module == "Sales" || module == "Admin")
            new() { PromptKind = PromptKind.AnalyzeProductImage, Markdown = SystemPromptConfiguration.GetAnalyzeProductImageSystemPromptMarkdown(), TenantId = tenantToAdd.Id }
            //#endif
        ], cancellationToken);
        //#endif

        // Until now its sub domain showed the fallback tenant's pages.
        await responseCacheService.SaveAndPurgeTenant(tenantToAdd, cancellationToken);

        return tenantToAdd.Map();
    }

    /// <summary>
    /// <inheritdoc cref="AppFeatures.Management.Tenant_Manage"/>
    /// </summary>
    [HttpPut]
    [Authorize(Policy = AppFeatures.Management.Tenant_Manage), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> Update(TenantDto dto, CancellationToken cancellationToken)
    {
        if (dto.Id != User.GetTenantId())
            throw new ResourceNotFoundException().WithData("Reason", "Admins may only update the tenant they're currently signed into.");

        var entityToUpdate = await DbContext.Tenants.FindAsync([dto.Id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        var isActive = entityToUpdate.IsActive;
        var (previousName, previousDomain) = (entityToUpdate.Name, entityToUpdate.Domain);

        dto.Patch(entityToUpdate);

        entityToUpdate.IsActive = isActive; // Only global admins can toggle IsActive (See TenantManagementController.Update).

        await Validate(entityToUpdate, cancellationToken);

        await responseCacheService.SaveAndPurgeTenant(entityToUpdate, previousName, previousDomain, cancellationToken);

        return entityToUpdate.Map();
    }

    /// <summary>
    /// <inheritdoc cref="ITenantController.Close"/>
    /// </summary>
    [HttpPost, Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> Close(CloseTenantRequestDto request, CancellationToken cancellationToken)
    {
        var tenant = await FindTenantTheUserMayClose(request.Id, cancellationToken);

        if (tenant.IsActive is false)
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        // Visitors of the app's own host are served by it (See TenantManagementController.Update).
        if (tenant.Id == TenantConfiguration.FallbackTenantId)
            throw new BadRequestException().WithData("Reason", "The fallback tenant can't be closed.");

        if (string.Equals(request.Name?.Trim(), tenant.DisplayName, StringComparison.OrdinalIgnoreCase) is false)
            throw new ResourceValidationException((nameof(CloseTenantRequestDto.Name), [Localizer[nameof(AppStrings.TypeTenantNameToClose), tenant.DisplayName!]]));

        await tenantClosing.Close(tenant, (User.GetUserId(), User.GetSessionId()), AppSettings.Identity.TenantClosingPeriod, Request.GetWebAppUrl(), cancellationToken);

        return tenant.Map();
    }

    /// <summary>
    /// <inheritdoc cref="ITenantController.OpenAgain"/>
    /// </summary>
    [HttpPost("{id}"), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> OpenAgain(Guid id, CancellationToken cancellationToken)
    {
        var tenant = await FindTenantTheUserMayClose(id, cancellationToken);

        // One whose time is up may be half deleted already.
        if (tenant.DeletionOn is null || tenant.DeletionOn <= TimeProvider.GetUtcNow())
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        await tenantClosing.OpenAgain(tenant, cancellationToken);

        return tenant.Map();
    }

    /// <summary>The user may be in another tenant, or in none once theirs is closed, so their claims don't say whether they are its admin.</summary>
    private async Task<bool> MayClose(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        return User.HasFeature(AppFeatures.Management.Tenant_Manage_Global)
            || await DbContext.AdminsOf(id).AnyAsync(user => user.Id == userId, cancellationToken);
    }

    private async Task<Tenant> FindTenantTheUserMayClose(Guid id, CancellationToken cancellationToken)
    {
        if (await MayClose(id, cancellationToken) is false)
            throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        return await DbContext.Tenants.FindAsync([id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);
    }

    /// <summary>
    /// <inheritdoc cref="ITenantController.VerifyDomain"/>
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AppFeatures.Management.Tenant_Manage), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> VerifyDomain(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var tenant = await DbContext.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        await tenantDomains.Verify(tenant, cancellationToken);

        return tenant.Map();
    }

    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    [Authorize(Policy = AppFeatures.Management.Tenant_Invite), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task InviteUser(InviteUserToTenantRequestDto request, CancellationToken cancellationToken)
    {
        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);

        var tenantId = User.GetTenantId() ?? throw new InvalidOperationException("TenantId is required for inviting a user.");

        var tenant = await DbContext.Tenants.FindAsync([tenantId], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        await EnsureMayInviteToday(cancellationToken);

        var user = await userManager.FindUser(new() { Email = request.Email, PhoneNumber = request.PhoneNumber })
            ?? await userManager.CreateUserWithMembersRole(new IdentityRequestDto { Email = request.Email, PhoneNumber = request.PhoneNumber });

        var membership = await DbContext.TenantMemberships.FirstOrDefaultAsync(tm => tm.TenantId == tenantId && tm.UserId == user.Id, cancellationToken);

        if (membership?.AcceptedOn is not null)
            throw new BadRequestException(Localizer[nameof(AppStrings.UserIsAlreadyInTenantErrorMessage)]);

        // Grant the tenant's members role so that once she accepts the invitation she actually gets its
        // features (e.g. the Dashboard). Freshly-created users already got it from CreateUserWithMembersRole above, but an
        // already-existing user (e.g. one who had signed in elsewhere first) would otherwise land in the tenant without
        // any role. AssignMembersRole is idempotent, so calling it for both is safe (See UserManagerExtensions.AssignMembersRole).
        await userManager.AssignMembersRole(user.Id, tenantId);

        var invitationLink = new Uri(HttpContext.Request.GetWebAppUrl(), PageUrls.ManageMyTenants);

        var inviterDisplayName = User.GetDisplayName();
        var tenantTitle = tenant.Title ?? tenant.Name!;

        var byEmail = string.IsNullOrWhiteSpace(request.Email) is false;

        if (membership is null)
        {
            // The invitation gets accepted the first time the user switches into the tenant (See IdentityController.Refresh).
            membership = new() { TenantId = tenantId, UserId = user.Id };
            await DbContext.TenantMemberships.AddAsync(membership, cancellationToken);
        }

        membership.InvitedAs = byEmail ? request.Email : request.PhoneNumber;
        DbContext.Audit(AuditAction.Invited, AuditItemType.Tenant, tenantId.ToString(), tenantTitle, user.Id, [new(InviteeField(membership), null, membership.InvitedAs)]);

        await DbContext.SaveChangesAsync(cancellationToken);

        if (byEmail)
        {
            // The sign-in form is filled with the address that was invited, which may be one of several they have.
            var emailedLink = new Uri(invitationLink, $"?email={Uri.EscapeDataString(user.Email!)}");
            await emailService.SendTenantInvitation(user, inviterDisplayName, tenantTitle, emailedLink, cancellationToken);
        }
        else
        {
            await emailService.InRecipientCulture(user, () => phoneService.SendSms(
                Localizer[nameof(AppStrings.TenantInvitationShortText), inviterDisplayName, tenantTitle, invitationLink.ToString()], user.PhoneNumber!), cancellationToken);
        }
    }

    [HttpGet, Authorize(Policy = AppFeatures.Management.Tenant_Invite)]
    public async Task<List<TenantInvitationDto>> GetInvitations(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var invitations = await DbContext.TenantMemberships.AsNoTracking()
            .Where(tm => tm.TenantId == tenantId && tm.AcceptedOn == null)
            .Include(tm => tm.User)
            .ToListAsync(cancellationToken);

        return [.. invitations.Select(tm => new TenantInvitationDto { UserId = tm.UserId, InvitedAs = tm.InvitedAs, DisplayName = tm.InvitedAs ?? tm.User!.DisplayName, HasLeft = tm.LastUsedOn is not null })
                              .OrderBy(invitation => invitation.DisplayName)];
    }

    [HttpDelete("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Tenant_Invite), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task TakeInvitationBack(Guid userId, CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var invitation = await DbContext.TenantMemberships
            .Include(tm => tm.User).Include(tm => tm.Tenant)
            .FirstOrDefaultAsync(tm => tm.TenantId == tenantId && tm.UserId == userId && tm.AcceptedOn == null, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantInvitationCouldNotBeFound)]);

        DbContext.TenantMemberships.Remove(invitation);
        DbContext.Audit(AuditAction.InvitationTakenBack, AuditItemType.Tenant, tenantId.ToString(), invitation.Tenant!.Title ?? invitation.Tenant.Name, userId,
            [new(InviteeField(invitation), invitation.InvitedAs ?? invitation.User!.DisplayName, null)]);
        DbContext.UserRoles.RemoveRange(await DbContext.UserRoles.Where(ur => ur.UserId == userId && ur.TenantId == tenantId).ToListAsync(cancellationToken));

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Each invitation is a message the app pays for, sent to whomever its sender names, so each one counts, one sent again too.</summary>
    private async Task EnsureMayInviteToday(CancellationToken cancellationToken)
    {
        var maxInvitations = User.GetQuota(AppQuotas.MaxInvitationsPerDay) ?? AppSettings.Identity.MaxInvitationsPerDay;

        if (maxInvitations is AppQuotas.UNLIMITED)
            return;

        var userId = User.GetUserId();
        var dayAgo = TimeProvider.GetUtcNow().AddDays(-1);

        if (await DbContext.AuditEntries.CountAsync(e => e.UserId == userId && e.At > dayAgo && e.Action == AuditAction.Invited, cancellationToken) >= maxInvitations)
            throw new BadRequestException(Localizer[nameof(AppStrings.MaxInvitationsReached), maxInvitations]);
    }

    /// <summary>The activity log names an invitee by the address the inviter typed, and someone who left the tenant by their name.</summary>
    private static string InviteeField(TenantMembership invitation) => invitation.InvitedAs is not { } invitedAs ? "Member" : invitedAs.Contains('@') ? "Email" : "PhoneNumber";

    private async Task Validate(Tenant tenant, CancellationToken cancellationToken)
    {
        // The custom domain is matched against the request host (case-insensitive), so it's stored as a lowercase host; a blank one becomes null.
        // It serves the tenant only once verified (See TenantDomains).
        tenant.Domain = string.IsNullOrWhiteSpace(tenant.Domain) ? null : tenant.Domain.Trim().ToLowerInvariant();
        tenant.AccentColor = string.IsNullOrWhiteSpace(tenant.AccentColor) ? null : tenant.AccentColor.Trim().ToLowerInvariant();

        var entry = DbContext.Entry(tenant);

        if ((entry.State is EntityState.Added || entry.Property(t => t.Name).IsModified)
            && ReservedTenantNames.IsReserved(tenant.Name, tenantDomains.GetAppHosts(Request)))
            throw new ResourceValidationException((nameof(TenantDto.Name), [Localizer[nameof(AppStrings.ReservedTenantName), tenant.Name!]]));

        // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
        if ((entry.State is EntityState.Added || entry.Property(t => t.Name).IsModified)
            && await DbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Name == tenant.Name, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Name), [Localizer[nameof(AppStrings.DuplicateTenantName), tenant.Name!]]));

        if (tenant.Domain is not null
            && (entry.State is EntityState.Added || entry.Property(t => t.Domain).IsModified)
            && ReservedTenantNames.IsReservedDomain(tenant.Domain, tenantDomains.GetAppHosts(Request)))
            throw new ResourceValidationException((nameof(TenantDto.Domain), [Localizer[nameof(AppStrings.ReservedTenantDomain), tenant.Domain]]));

        if (tenant.Domain is not null
            && (entry.State is EntityState.Added || entry.Property(t => t.Domain).IsModified)
            && await DbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Domain == tenant.Domain && t.DomainVerifiedOn != null, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Domain), [Localizer[nameof(AppStrings.DuplicateTenantDomain), tenant.Domain]]));

        tenantDomains.OnDomainSaved(tenant);
    }
}
