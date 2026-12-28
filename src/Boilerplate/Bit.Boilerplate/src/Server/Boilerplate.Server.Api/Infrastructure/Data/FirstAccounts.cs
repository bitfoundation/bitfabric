//+:cnd:noEmit
using System.Net.Mail;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Infrastructure.Data;

/// <summary>
/// The accounts a new database starts with. In Development, the sample accounts README.md lists. Everywhere else, one global
/// admin with the email of <c>Identity:FirstAdminEmail</c> and no password, who signs in with a code sent to it.
/// </summary>
public static class FirstAccounts
{
    private const string SamplePassword = "12345678";

    public static async Task Add(IServiceProvider services)
    {
        var dbContext = services.GetRequiredService<AppDbContext>();

        if (await dbContext.Users.AnyAsync())
            return;

        var normalizer = services.GetRequiredService<ILookupNormalizer>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var globalAdmin = new UserRole { RoleId = Guid.Parse("8ff71671-a1d6-5f97-abb9-d87d7b47d6e7") };

        if (services.GetRequiredService<IHostEnvironment>().IsDevelopment() is false)
        {
            if (MailAddress.TryCreate(services.GetRequiredService<IConfiguration>()["Identity:FirstAdminEmail"], out var email) is false)
                throw new InvalidOperationException("Identity:FirstAdminEmail isn't an email address. Set it to the email of the app's first global admin, who signs in with a code sent to it.");

            await dbContext.Users.AddAsync(NewUser(Guid.CreateSequentialGuid(), email.Address, email.Address, globalAdmin));
        }
        else
        {
            var passwordHash = new PasswordHasher<User>().HashPassword(new(), SamplePassword);

            var test = NewSample("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7", "test", "Boilerplate test account", globalAdmin);
            test.PhoneNumber = "+31684207362";
            test.PhoneNumberConfirmed = true;
            await dbContext.Users.AddAsync(test);

            //#if (multitenant == true)
            // Each tenant's admin, and a member who isn't one.
            await dbContext.Users.AddRangeAsync(
                NewSample("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5", "willow-admin", "Willow Home admin", new() { RoleId = Guid.Parse("7ff71671-a1d6-5f97-abb9-d87d7b47d6e9"), TenantId = TenantConfiguration.FallbackTenantId }),
                NewSample("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4", "willow-user", "Willow Home member", new() { RoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"), TenantId = TenantConfiguration.FallbackTenantId }),
                NewSample("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6", "summit-admin", "Summit Outdoor admin", new() { RoleId = Guid.Parse("7ff71671-a1d6-5f97-abb9-d87d7b47d6ea"), TenantId = TenantConfiguration.SummitTenantId }),
                NewSample("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8", "summit-user", "Summit Outdoor member", new() { RoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9"), TenantId = TenantConfiguration.SummitTenantId }));
            //#endif

            User NewSample(string id, string name, string fullName, UserRole role)
            {
                var user = NewUser(Guid.Parse(id), name, $"{name}@bitfabric.co", role);
                user.FullName = fullName;
                user.Gender = Gender.Other;
                user.BirthDate = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default);
                user.PasswordHash = passwordHash;
                return user;
            }
        }

        await dbContext.SaveChangesAsync();

        User NewUser(Guid id, string userName, string email, UserRole role) => new()
        {
            Id = id,
            CreatedOn = now,
            UserName = userName,
            NormalizedUserName = normalizer.NormalizeName(userName),
            Email = email,
            NormalizedEmail = normalizer.NormalizeEmail(email),
            EmailConfirmed = true,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            //#if (multitenant == true)
            // Accepted, so a sign-in selects the tenant (See IdentityController.GetTenantId).
            TenantMemberships = [new() { TenantId = role.TenantId ?? TenantConfiguration.FallbackTenantId, AcceptedOn = now }],
            //#endif
            Roles = [role]
        };
    }
}
