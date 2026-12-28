//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Identity.Configurations;

public partial class UserConfiguration : IEntityTypeConfiguration<User>
{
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
