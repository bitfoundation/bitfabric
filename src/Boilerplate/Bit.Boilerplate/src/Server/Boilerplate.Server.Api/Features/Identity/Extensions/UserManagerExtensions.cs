//+:cnd:noEmit

namespace Microsoft.AspNetCore.Identity;

public static partial class UserManagerExtensions
{
    extension(UserManager<User> userManager)
    {
        public async Task<User?> FindUser(IdentityRequestDto identity)
        {
            User? user = default;

            var (userName, email, phoneNumber) = (identity.UserName, identity.Email, identity.PhoneNumber);

            if (userName is null && email is null && phoneNumber is null)
                throw new InvalidOperationException();

            if (string.IsNullOrWhiteSpace(userName) is false)
            {
                user = await userManager.FindByNameAsync(userName!);
            }

            if (user is null && string.IsNullOrWhiteSpace(email) is false)
            {
                user = await userManager.FindByEmailAsync(email!);
            }

            if (user is null && string.IsNullOrWhiteSpace(phoneNumber) is false)
            {
                user = await userManager.FindByPhoneNumber(phoneNumber);
            }

            return user;
        }

        public Task<User?> FindByPhoneNumber(string phoneNumber)
        {
            return userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
        }

        /// <summary>Whether the user is a global admin and no other one is enabled. Only a global admin makes another, so there has to be one.</summary>
        public async Task<bool> IsLastGlobalAdmin(Guid userId, CancellationToken cancellationToken)
        {
            var globalAdminIds = await userManager.Users
                .Where(u => u.Roles.Any(r => r.Role!.Name == AppRoles.GlobalAdmin) && (u.Id == userId || u.DisabledOn == null))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            return globalAdminIds is [var only] && only == userId;
        }

        public async Task<User> CreateUserWithMembersRole(IdentityRequestDto request, string? password = null)
        {
            // Auto-provisioning needs an identifier the confirmation can be delivered to. A userName-only request
            // would otherwise commit a row that can never be confirmed or contacted, while permanently taking that user name.
            if (string.IsNullOrWhiteSpace(request.Email) && string.IsNullOrWhiteSpace(request.PhoneNumber))
                throw new ResourceNotFoundException(nameof(AppStrings.UserNotFound));

            // See SignUpRequestDto.Validate
            if (string.IsNullOrWhiteSpace(request.Email) is false && string.IsNullOrWhiteSpace(request.PhoneNumber) is false)
                throw new BadRequestException(nameof(AppStrings.EitherProvideEmailOrPhoneNumber));

            return await userManager.CreateUserWithMembersRole(new User
            {
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                UserName = request.UserName
            }, password);
        }

        public async Task<User> CreateUserWithMembersRole(User userToAdd, string? password = null)
        {
            if (string.IsNullOrWhiteSpace(userToAdd.UserName))
            {
                userToAdd.UserName = Guid.CreateVersion7().ToString("N"); // An email can hold characters a user name can't, or be someone else's user name.
            }

            userToAdd.CreatedOn = userManager.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

            // Without a password the rules of App settings have nothing to check; the owner can set one with Forgot password.
            var result = string.IsNullOrEmpty(password)
                ? await userManager.CreateAsync(userToAdd)
                : await userManager.CreateAsync(userToAdd, password);

            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

            //#if (multitenant == true)
            // The freshly-created user gets the current tenant's members role (See AssignMembersRole).
            var tenantId = userManager.ServiceProvider.GetRequiredService<TenantProvider>().GetCurrentTenantId();
            await userManager.AssignMembersRole(userToAdd.Id, tenantId);
            //#endif
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            //#if (multitenant != true)
            result = await userManager.AddToRoleAsync(userToAdd, AppRoles.Members);

            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());
            //#endif
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif

            return userToAdd;
        }

        //#if (multitenant == true)
        /// <summary>
        /// Grants the given tenant's members role to the user, unless she already has it or that tenant has no members role.
        /// Members is a per-tenant role (See RoleConfiguration and TenantController.Create), so its name isn't globally
        /// unique and userManager.AddToRoleAsync (which resolves the role by its name) can't be used; the tenant's members
        /// role is assigned directly instead (like RoleManagementController.SetUserRole manages UserRoles).
        /// Both freshly-created users (See CreateUserWithMembersRole) and already-existing invitees (See
        /// TenantController.InviteUser) go through here, so accepting an invitation actually unlocks the tenant's members
        /// features (e.g. the Dashboard). If that tenant happens to have no members role, the user is simply left without one.
        /// </summary>
        public async Task AssignMembersRole(Guid userId, Guid tenantId)
        {
            var dbContext = userManager.ServiceProvider.GetRequiredService<AppDbContext>();

            var membersRoleId = await dbContext.Roles
                .Where(role => role.Name == AppRoles.Members && role.TenantId == tenantId)
                .Select(role => (Guid?)role.Id)
                .FirstOrDefaultAsync();

            if (membersRoleId is null)
                return;

            // Adding it twice would violate the UserRoles primary key, so skip if she already has it (e.g. she was just
            // created with it, then invited into the same tenant).
            if (await dbContext.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == membersRoleId.Value))
                return;

            await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = membersRoleId.Value, TenantId = tenantId });
            await dbContext.SaveChangesAsync();
        }
        //#endif
    }
}
