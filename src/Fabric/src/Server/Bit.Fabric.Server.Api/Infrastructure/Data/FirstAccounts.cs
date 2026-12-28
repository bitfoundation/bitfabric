using System.Net.Mail;
using Bit.Fabric.Server.Api.Features.Tenants;

namespace Bit.Fabric.Server.Api.Infrastructure.Data;

/// <summary>
/// The accounts a new database starts with. In Development, the sample accounts of the Store team. Everywhere else, one global
/// admin with the email of <c>Identity:FirstAdminEmail</c> and no password, who signs in with a code sent to it.
/// </summary>
public static class FirstAccounts
{
    private const string SamplePassword = "40918412";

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

            var test = NewSample("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7", "test", "Bit.Fabric test account", globalAdmin);
            test.PhoneNumber = "+31684207362";
            test.PhoneNumberConfirmed = true;

            await dbContext.Users.AddRangeAsync(
                test,
                NewSample("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5", "store-admin", "Store tenant admin", new() { RoleId = Guid.Parse("7ff71671-a1d6-5f97-abb9-d87d7b47d6e9"), TenantId = TenantConfiguration.SeededTenantId }),
                NewSample("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4", "store-user", "Store tenant user", new() { RoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"), TenantId = TenantConfiguration.SeededTenantId }));

            User NewSample(string id, string name, string fullName, UserRole role)
            {
                var user = NewUser(Guid.Parse(id), name, $"{name}@bitfabric.co", role);
                user.FullName = fullName;
                user.Gender = Gender.Other;
                user.BirthDate = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default);
                user.PasswordHash = passwordHash;
                // Accepted, so a sign-in selects the team (See IdentityController.GetTenantId).
                user.TenantMemberships = [new() { TenantId = TenantConfiguration.SeededTenantId, AcceptedOn = now }];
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
            Roles = [role]
        };
    }
}
