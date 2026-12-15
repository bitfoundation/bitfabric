using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Features.Growth;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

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

        // Each new tenant gets the default system prompts upon creation.
        await DbContext.SystemPrompts.AddRangeAsync([
            new() { PromptKind = PromptKind.Support, Markdown = SystemPromptConfiguration.GetInitialSystemPromptMarkdown(), TenantId = tenantToAdd.Id },
        ], cancellationToken);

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

    [HttpPost]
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
            // Creates the user with a random password. The user can reset it later.
            user = await userManager.CreateUserWithMembersRole(new IdentityRequestDto { Email = request.Email, PhoneNumber = request.PhoneNumber });
            GrowthMetrics.AccountCreated(GrowthMetrics.ViaInvitation);
        }

        if (await DbContext.TenantMemberships.AnyAsync(tm => tm.TenantId == tenantId && tm.UserId == user.Id, cancellationToken))
            throw new BadRequestException(Localizer[nameof(AppStrings.UserIsAlreadyInTenantErrorMessage)]);

        // Grant the tenant's members role so that once she accepts the invitation she actually gets its
        // features (e.g. the Dashboard). Freshly-created users already got it from CreateUserWithMembersRole above, but an
        // already-existing user (e.g. one who had signed in elsewhere first) would otherwise land in the tenant without
        // any role. AssignMembersRole is idempotent, so calling it for both is safe (See UserManagerExtensions.AssignMembersRole).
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

        if (string.IsNullOrWhiteSpace(user.Email) is false)
        {
            sendMessagesTasks.Add(emailService.SendTenantInvitation(user, inviterDisplayName, tenantTitle, invitationLink, cancellationToken));
        }

        if (string.IsNullOrWhiteSpace(user.PhoneNumber) is false)
        {
            var smsMessage = Localizer[nameof(AppStrings.TenantInvitationShortText), inviterDisplayName, tenantTitle, invitationLink.ToString()].ToString();
            sendMessagesTasks.Add(phoneService.SendSms(smsMessage, user.PhoneNumber!));
        }

        await Task.WhenAll(sendMessagesTasks);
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
