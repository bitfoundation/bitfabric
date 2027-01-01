using Bit.Fabric.Server.Api.Features.Growth;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Infrastructure.RequestPipeline;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace Bit.Fabric.Server.Api.Features.Tenants;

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
    [AutoInject] private StatusPageService statusPages = default!;

    [HttpGet]
    public async Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        if (tenantId is null)
            return null;

        return await DbContext.Tenants.Where(t => t.Id == tenantId).Project().FirstOrDefaultAsync(cancellationToken);
    }

    [HttpGet, Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    public Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken)
    {
        return Task.FromResult(new TenantProfileDto { Id = User.GetTenantId()!.Value, FeatureSwitches = AppSettings.FeatureSwitches });
    }

    /// <summary>
    /// Asks for no elevated access: it gives its maker an empty tenant and nothing of anyone else's. Renaming, inviting
    /// and leaving do ask.
    /// </summary>
    [HttpPost]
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

        await DbContext.SaveChangesAsync(cancellationToken);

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

        dto.Patch(entityToUpdate);

        entityToUpdate.IsActive = isActive; // Only global admins can toggle IsActive (See TenantManagementController.Update).

        await Validate(entityToUpdate, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        // Its status pages show the team's logo, accent color and website.
        await statusPages.PurgeTeam(entityToUpdate.Id, cancellationToken);

        return entityToUpdate.Map();
    }

    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    [Authorize(Policy = AppFeatures.Management.Tenant_Invite), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task InviteUser(InviteUserToTenantRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) && string.IsNullOrWhiteSpace(request.PhoneNumber))
            throw new BadRequestException(Localizer[nameof(AppStrings.EitherProvideEmailOrPhoneNumber)]);

        request.PhoneNumber = phoneService.NormalizePhoneNumber(request.PhoneNumber);

        var tenantId = User.GetTenantId() ?? throw new InvalidOperationException("TenantId is required for inviting a user.");

        var tenant = await DbContext.Tenants.FindAsync([tenantId], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        var user = await userManager.FindUser(new() { Email = request.Email, PhoneNumber = request.PhoneNumber });

        if (user is null)
        {
            user = await userManager.CreateUser(new IdentityRequestDto { Email = request.Email, PhoneNumber = request.PhoneNumber });
            GrowthMetrics.AccountCreated(GrowthMetrics.ViaInvitation);
        }

        if (await DbContext.TenantMemberships.AnyAsync(tm => tm.TenantId == tenantId && tm.UserId == user.Id, cancellationToken))
            throw new BadRequestException(Localizer[nameof(AppStrings.UserIsAlreadyInTenantErrorMessage)]);

        // Grant the tenant's members role so that once she accepts the invitation she actually gets its
        // features (e.g. the Dashboard). An account belongs to no team when it is created, so new and existing invitees alike need it.
        await userManager.AssignMembersRole(user.Id, tenantId);

        var invitationLink = new Uri(HttpContext.Request.GetWebAppUrl(), PageUrls.ManageMyTenants);

        await DbContext.TenantMemberships.AddAsync(new()
        {
            TenantId = tenantId,
            UserId = user.Id,
            AcceptedOn = null // The invitation gets accepted the first time the user switches into the tenant (See IdentityController.Refresh).
        }, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        var inviterDisplayName = User.GetDisplayName();
        var tenantTitle = tenant.Title ?? tenant.Name!;

        List<Task> sendMessagesTasks = [];

        // Only where the inviter typed: with both typed, the account found may have just one of them.
        if (user.Email is not null && userManager.NormalizeEmail(request.Email) == user.NormalizedEmail)
        {
            sendMessagesTasks.Add(emailService.SendTenantInvitation(user, inviterDisplayName, tenantTitle, invitationLink, cancellationToken));
        }

        if (user.PhoneNumber is not null && request.PhoneNumber == user.PhoneNumber)
        {
            var smsMessage = Localizer[nameof(AppStrings.TenantInvitationShortText), inviterDisplayName, tenantTitle, QueryHelpers.AddQueryString(invitationLink.ToString(), "culture", CultureInfo.CurrentUICulture.Name)].ToString();
            sendMessagesTasks.Add(phoneService.SendSms(smsMessage, user.PhoneNumber));
        }

        await Task.WhenAll(sendMessagesTasks);
    }

    [HttpGet, Authorize(Policy = AppFeatures.Management.Tenant_Invite)]
    public async Task<List<TenantInvitationDto>> GetInvitations(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var invitations = await DbContext.TenantMemberships.AsNoTracking()
            .Where(tm => tm.TenantId == tenantId && tm.AcceptedOn == null)
            .Include(tm => tm.User)
            .ToListAsync(cancellationToken);

        return [.. invitations.Select(tm => new TenantInvitationDto { UserId = tm.UserId, DisplayName = tm.User!.DisplayName, HasLeft = tm.LastUsedOn is not null })
                              .OrderBy(invitation => invitation.DisplayName)];
    }

    [HttpDelete("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Tenant_Invite), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task TakeInvitationBack(Guid userId, CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var invitation = await DbContext.TenantMemberships.FirstOrDefaultAsync(tm => tm.TenantId == tenantId && tm.UserId == userId && tm.AcceptedOn == null, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantInvitationCouldNotBeFound)]);

        DbContext.TenantMemberships.Remove(invitation);
        DbContext.UserRoles.RemoveRange(await DbContext.UserRoles.Where(ur => ur.UserId == userId && ur.TenantId == tenantId).ToListAsync(cancellationToken));

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task Validate(Tenant tenant, CancellationToken cancellationToken)
    {
        tenant.AccentColor = string.IsNullOrWhiteSpace(tenant.AccentColor) ? null : tenant.AccentColor.Trim().ToLowerInvariant();
        tenant.WebsiteUrl = string.IsNullOrWhiteSpace(tenant.WebsiteUrl) ? null : tenant.WebsiteUrl.Trim();

        var entry = DbContext.Entry(tenant);

        // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
        if ((entry.State is EntityState.Added || entry.Property(t => t.Name).IsModified)
            && await DbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Name == tenant.Name, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Name), [Localizer[nameof(AppStrings.DuplicateTenantName), tenant.Name!]]));
    }
}
