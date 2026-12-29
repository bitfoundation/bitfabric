//+:cnd:noEmit
using System.Buffers.Binary;
using System.Security.Cryptography;
//#if (database == "MySql")
using MySql.EntityFrameworkCore.Extensions;
//#endif

namespace Boilerplate.Server.Api.Features.Identity.Configurations;

public partial class UserConfiguration : IEntityTypeConfiguration<User>
{
    private static readonly string seedPasswordHash = HashSeedPassword("12345678", Guid.Parse("AC87AA5B-4B37-4E52-8468-2D5DF24AF256"));

    /// <summary>Identity's V3 format, salted with the project's own GUID, so the model stays the same on every run.</summary>
    private static string HashSeedPassword(string password, Guid projectId)
    {
        var salt = projectId.ToByteArray();
        var subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA512, 32);
        var hash = new byte[13 + salt.Length + subkey.Length];

        hash[0] = 0x01;
        BinaryPrimitives.WriteUInt32BigEndian(hash.AsSpan(1), 2);
        BinaryPrimitives.WriteUInt32BigEndian(hash.AsSpan(5), 100_000);
        BinaryPrimitives.WriteUInt32BigEndian(hash.AsSpan(9), (uint)salt.Length);
        salt.CopyTo(hash, 13);
        subkey.CopyTo(hash, 13 + salt.Length);

        return Convert.ToBase64String(hash);
    }

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasMany(user => user.Roles)
            .WithOne(ur => ur.User)
            .HasForeignKey(ur => ur.UserId);

        builder.HasMany(user => user.Claims)
            .WithOne(ur => ur.User)
            .HasForeignKey(ur => ur.UserId);

        builder.HasMany(user => user.Tokens)
            .WithOne(ut => ut.User)
            .HasForeignKey(ut => ut.UserId);

        builder.HasMany(user => user.Logins)
            .WithOne(ul => ul.User)
            .HasForeignKey(ul => ul.UserId);

        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (database == "MySql")
        // MySQL takes é for e by default, and an address that only looks like someone's would find their account.
        builder.Property(user => user.NormalizedEmail).ForMySQLHasCollation("utf8mb4_bin");
        builder.Property(user => user.NormalizedUserName).ForMySQLHasCollation("utf8mb4_bin");

        //#elif (database == "SqlServer")
        // SQL Server takes ß for ss by default, and an address that only looks like someone's would find their account.
        builder.Property(user => user.NormalizedEmail).UseCollation("Latin1_General_100_BIN2");
        builder.Property(user => user.NormalizedUserName).UseCollation("Latin1_General_100_BIN2");

        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        const string userName = "test";
        const string email = "test@bitfabric.co";

        builder.HasData([new User
        {
            Id = Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"),
            EmailConfirmed = true,
            LockoutEnabled = true,
            Gender = Gender.Other,
            BirthDate = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default),
            FullName = "Boilerplate test account",
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailTokenRequestedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default),
            PhoneNumber = "+31684207362",
            PhoneNumberConfirmed = true,
            SecurityStamp = "959ff4a9-4b07-4cc1-8141-c5fc033daf83",
            ConcurrencyStamp = "315e1a26-5b3a-4544-8e91-2760cd28e231",
            PasswordHash = seedPasswordHash,
        }]);

        //#if (multitenant == true)
        // Each tenant's admin, and a member who isn't one (See TenantMembershipConfiguration and UserRoleConfiguration).
        SeedUser("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5", "willow-admin", "Willow Home admin", securityStamp: "869ff4a9-4b07-4cc1-8141-c5fc033daf82", concurrencyStamp: "425e1a26-5b3a-4544-8e91-2760cd28e230");
        SeedUser("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4", "willow-user", "Willow Home member", securityStamp: "469ff4a9-4b07-4cc1-8141-c5fc033daf84", concurrencyStamp: "435e1a26-5b3a-4544-8e91-2760cd28e229");
        SeedUser("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6", "summit-admin", "Summit Outdoor admin", securityStamp: "769ff4a9-4b07-4cc1-8141-c5fc033daf85", concurrencyStamp: "445e1a26-5b3a-4544-8e91-2760cd28e228");
        SeedUser("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8", "summit-user", "Summit Outdoor member", securityStamp: "569ff4a9-4b07-4cc1-8141-c5fc033daf86", concurrencyStamp: "455e1a26-5b3a-4544-8e91-2760cd28e227");

        void SeedUser(string id, string name, string fullName, string securityStamp, string concurrencyStamp)
        {
            var address = $"{name}@bitfabric.co";

            builder.HasData(new User
            {
                Id = Guid.Parse(id),
                EmailConfirmed = true,
                LockoutEnabled = true,
                Gender = Gender.Other,
                BirthDate = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default),
                FullName = fullName,
                UserName = name,
                NormalizedUserName = name.ToUpperInvariant(),
                Email = address,
                NormalizedEmail = address.ToUpperInvariant(),
                EmailTokenRequestedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default),
                SecurityStamp = securityStamp,
                ConcurrencyStamp = concurrencyStamp,
                PasswordHash = seedPasswordHash,
            });
        }
        //#endif

        // Indexed on the NORMALIZED column, because that is the one every lookup uses (UserStore.FindByEmailAsync
        // queries NormalizedEmail with SingleOrDefaultAsync, and the base EmailIndex is NOT unique). A unique index on
        // the raw Email column would let `victim@x.com` and `Victim@x.com` both be inserted under a case-sensitive
        // collation - SQLite's and PostgreSQL's default - after which every FindByEmailAsync for that address throws
        // "Sequence contains more than one element" for good.
        builder.HasUniqueIndexOnNullable(b => b.NormalizedEmail);

        builder.HasUniqueIndexOnNullable(b => b.PhoneNumber);

        builder.HasIndex(user => user.CreatedOn)
            //#if (database == "PostgreSQL")
            .HasFilter($"NOT \"{nameof(User.EmailConfirmed)}\" AND NOT \"{nameof(User.PhoneNumberConfirmed)}\"")
            //#elif (database == "SqlServer")
            .HasFilter($"[{nameof(User.EmailConfirmed)}] = 0 AND [{nameof(User.PhoneNumberConfirmed)}] = 0")
            //#elif (database == "Sqlite")
            .HasFilter($"NOT [{nameof(User.EmailConfirmed)}] AND NOT [{nameof(User.PhoneNumberConfirmed)}]")
            //#endif
            ;
    }
}
