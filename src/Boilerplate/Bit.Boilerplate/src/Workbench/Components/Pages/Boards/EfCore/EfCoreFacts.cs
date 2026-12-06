//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>A kind of property, how the project declares it, and why, for the nullability table.</summary>
public sealed record EfCoreNullability(string Kind, string Declaration, bool IsNullable, string Why);

/// <summary>Where a migration runs, who applies it there, and the file or command that does.</summary>
public sealed record EfCoreMigrationPlace(string Key, string IconName, string Where, string Who, string How);

/// <summary>
/// What the Entity Framework Core board shows, read from the code it points at.
/// Each part is in the template's conditions of what it describes, as the guide is, so a project sees its own database,
/// api, deployment and offline database. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class EfCoreFacts
{
    public const string DbContextFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/AppDbContext.cs";
    public const string ProgramFile = "src/Server/Boilerplate.Server.Api/Program.cs";
    public const string MigrationsFolder = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/Migrations/";

    //#if (module == "Admin" || module == "Sales")
    // The board's examples: the guide's own Category and Product, which a project has with the Admin or the Sales module.
    public const string EntityFile = "src/Server/Boilerplate.Server.Api/Features/Categories/Category.cs";
    public const string OneSideFile = "src/Server/Boilerplate.Server.Api/Features/Products/Product.cs";
    public const string ConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryConfiguration.cs";

    public static readonly GuideExcerpt DbContext = new(DbContextFile, """
        public partial class AppDbContext
            : IdentityDbContext<User, Role, Guid, UserClaim, UserRole, UserLogin, RoleClaim, UserToken>
        {
            public DbSet<Category> Categories { get; set; } = default!;
            public DbSet<Product> Products { get; set; } = default!;
            // ... one DbSet per table

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
                ConfigureConcurrencyToken(modelBuilder);
            }
        }
        """, [4, 5, 11, 12]);

    public static readonly GuideExcerpt Folders = new("src/Server/Boilerplate.Server.Api/Features/", """
        Features/
        ├── Categories/
        │   ├── Category.cs                 the entity
        │   ├── CategoryConfiguration.cs    its rules
        │   ├── CategoriesMapper.cs
        │   └── CategoryController.cs
        ├── Products/
        ├── Identity/
        │   ├── Models/                     User.cs, Role.cs, ...
        │   └── Configurations/             UserConfiguration.cs, ...
        └── ...
        """, [3, 4]);

    public static readonly GuideExcerpt Entity = new(EntityFile, """
        public partial class Category
        {
            public Guid Id { get; set; }

            [Required, MaxLength(64)]
            public string? Name { get; set; }

            [MaxLength(16)]
            public string? Color { get; set; }

            public long Version { get; set; }

            public IList<Product> Products { get; set; } = [];
        }
        """, [11, 13]);

    public static readonly GuideExcerpt OneSide = new(OneSideFile, """
        [ForeignKey(nameof(CategoryId))]
        public Category? Category { get; set; }

        public Guid CategoryId { get; set; }
        """, [2]);

    public static readonly GuideExcerpt Include = new("A query in a controller", """
        // Category is null: related rows aren't loaded
        var product = await dbContext.Products.FirstAsync();

        // Category is loaded
        var product = await dbContext.Products.Include(p => p.Category).FirstAsync();
        """, [5]);

    public static readonly GuideExcerpt Configuration = new(ConfigurationFile, """
        public partial class CategoryConfiguration : IEntityTypeConfiguration<Category>
        {
            public void Configure(EntityTypeBuilder<Category> builder)
            {
                builder.HasIndex(p => p.Name).IsUnique();

                builder.HasData(
                    new() { Id = Guid.Parse("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), Name = "Ford", Color = "#FFCD56", Version = 1 },
                    new() { Id = Guid.Parse("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), Name = "Nissan", Color = "#FF6384", Version = 1 });
            }
        }
        """, [5, 7, 8, 9]);

    public const string DbSetExample = "`dbContext.Categories`";
    public const string DtoExample = "`CategoryDto` in `Shared/Features/Categories`";
    public const string OneSideText = "A product keeps its category's id, which is always set, and the category itself, which is there only once loaded:";
    public const string UniqueText = "`HasIndex(...).IsUnique()` makes the database refuse a duplicate name, even from two requests at the same moment.";

    public static readonly GuideCheck IncludeCheck = new("include", "product.Category is null right after dbContext.Products.FirstAsync(). Why?",
    [
        new("include", "Related rows aren't loaded unless you Include them", true, "Products.Include(p => p.Category) loads it in the same query."),
        new("fk", "The category's id wasn't saved", false, "CategoryId is a Guid that is always set; only the navigation isn't loaded."),
        new("type", "Category should be declared without the ?", false, "That only hides it from the compiler; it would still be null.")
    ]);

    public static readonly EfCoreNullability[] Nullability =
    [
        new("Required string", "[Required, MaxLength(64)]\npublic string? Name { get; set; }", true, "The object exists before its values do: [Required] is the rule, string? is honest about the moment before it."),
        new("The \"one\" side", "public Category? Category { get; set; }", true, "It's null until you load it with Include."),
        new("The \"many\" side", "public IList<Product> Products { get; set; } = [];", false, "Never null, so Add and foreach need no check."),
        new("Value type", "public Guid Id { get; set; }", false, "It always has a value, Guid.Empty at worst."),
        new("Optional value", "public DateTimeOffset? BirthDate { get; set; }", true, "null means \"not given\".")
    ];

    /// <summary>The entities and configurations the context visual gathers, and the tables they map to.</summary>
    public static readonly (string Entity, string Configuration)[] VisualFeatures =
    [
        ("Category.cs", "CategoryConfiguration.cs"),
        ("Product.cs", "ProductConfiguration.cs"),
        ("User.cs", "UserConfiguration.cs")
    ];

    public static readonly string[] VisualTables = ["Categories", "Products", "Users"];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    // The board's examples: Identity's users and their sessions, and attachments, which every project has.
    public const string EntityFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Models/UserSession.cs";
    public const string OneSideFile = EntityFile;
    public const string ConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/UserConfiguration.cs";

    public static readonly GuideExcerpt DbContext = new(DbContextFile, """
        public partial class AppDbContext
            : IdentityDbContext<User, Role, Guid, UserClaim, UserRole, UserLogin, RoleClaim, UserToken>
        {
            public DbSet<UserSession> UserSessions { get; set; } = default!;
            public DbSet<Attachment> Attachments { get; set; } = default!;
            // ... one DbSet per table

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
                ConfigureConcurrencyToken(modelBuilder);
            }
        }
        """, [4, 5, 11, 12]);

    public static readonly GuideExcerpt Folders = new("src/Server/Boilerplate.Server.Api/Features/", """
        Features/
        ├── Attachments/
        │   ├── Attachment.cs                 the entity
        │   ├── AttachmentConfiguration.cs    its rules
        │   └── AttachmentController.cs
        ├── Identity/
        │   ├── Models/                       User.cs, UserSession.cs, ...
        │   └── Configurations/               UserConfiguration.cs, ...
        └── ...
        """, [3, 4]);

    public static readonly GuideExcerpt Entity = new(EntityFile, """
        public partial class UserSession
        {
            public Guid Id { get; set; }

            public string? IP { get; set; }

            public long StartedOn { get; set; }

            public Guid UserId { get; set; }

            [ForeignKey(nameof(UserId))]
            public User? User { get; set; }
        }
        """, [9, 11, 12]);

    public static readonly GuideExcerpt OneSide = new(OneSideFile, """
        public Guid UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User? User { get; set; }
        """, [4]);

    public static readonly GuideExcerpt Include = new("A query in a controller", """
        // User is null: related rows aren't loaded
        var session = await dbContext.UserSessions.FirstAsync();

        // User is loaded
        var session = await dbContext.UserSessions.Include(s => s.User).FirstAsync();
        """, [5]);

    public static readonly GuideExcerpt Configuration = new(ConfigurationFile, """
        public partial class UserConfiguration : IEntityTypeConfiguration<User>
        {
            public void Configure(EntityTypeBuilder<User> builder)
            {
                builder.HasMany(user => user.Roles)
                    .WithOne(ur => ur.User)
                    .HasForeignKey(ur => ur.UserId);

                builder.HasData([new User { Id = Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"), UserName = "test", ... }]);

                builder.HasUniqueIndexOnNullable(b => b.NormalizedEmail);
            }
        }
        """, [5, 9, 11]);

    public const string DbSetExample = "`dbContext.UserSessions`";
    public const string DtoExample = "`UserDto` in `Shared/Features/Identity/Dtos`";
    public const string OneSideText = "A session keeps its user's id, which is always set, and the user itself, which is there only once loaded:";
    public const string UniqueText = "`HasUniqueIndexOnNullable(...)` makes the database refuse a duplicate email, even from two requests at the same moment, while any number of users can have none.";

    public static readonly GuideCheck IncludeCheck = new("include", "session.User is null right after dbContext.UserSessions.FirstAsync(). Why?",
    [
        new("include", "Related rows aren't loaded unless you Include them", true, "UserSessions.Include(s => s.User) loads it in the same query."),
        new("fk", "The user's id wasn't saved", false, "UserId is a Guid that is always set; only the navigation isn't loaded."),
        new("type", "User should be declared without the ?", false, "That only hides it from the compiler; it would still be null.")
    ]);

    public static readonly EfCoreNullability[] Nullability =
    [
        new("Required string", "[Required]\npublic string? Name { get; set; }", true, "The object exists before its values do: [Required] is the rule, string? is honest about the moment before it."),
        new("The \"one\" side", "public User? User { get; set; }", true, "It's null until you load it with Include."),
        new("The \"many\" side", "public List<UserSession> Sessions { get; set; } = [];", false, "Never null, so Add and foreach need no check."),
        new("Value type", "public Guid Id { get; set; }", false, "It always has a value, Guid.Empty at worst."),
        new("Optional value", "public DateTimeOffset? BirthDate { get; set; }", true, "null means \"not given\".")
    ];

    /// <summary>The entities and configurations the context visual gathers, and the tables they map to.</summary>
    public static readonly (string Entity, string Configuration)[] VisualFeatures =
    [
        ("User.cs", "UserConfiguration.cs"),
        ("UserSession.cs", "UserSessionConfiguration.cs"),
        ("Attachment.cs", "AttachmentConfiguration.cs")
    ];

    public static readonly string[] VisualTables = ["Users", "UserSessions", "Attachments"];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    //#if (database == "Sqlite")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt Migrate = new(ProgramFile, """
        {
            await using var scope = app.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync();
        }
        """, [4]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public static readonly GuideExcerpt Migrate = new(ProgramFile, """
        if (builder.Environment.IsDevelopment() || migrateDatabaseAndExit)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync();
        }
        """, [1, 5]);
    //#endif

    //#if (offlineDb == true)
    public const string OfflineDbContextFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Data/AppOfflineDbContext.cs";

    public static readonly GuideExcerpt OfflineDbContext = new(OfflineDbContextFile, """
        public partial class AppOfflineDbContext(DbContextOptions<AppOfflineDbContext> options) : OfflineDbContext(options)
        {
            public virtual DbSet<TodoItemDto> TodoItems { get; set; }

            public async Task InitializeAsync(CancellationToken cancellationToken)
            {
                await Database.MigrateAsync(cancellationToken);
            }
        }
        """, [3, 7]);
    //#endif

    /// <summary>Who moves an entity's Version on each save, which is what makes a stale save fail.</summary>
    //#if (database == "SqlServer")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string VersionMovedBy = "SQL Server moves it on every save, as a rowversion.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (database == "PostgreSQL")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string VersionMovedBy = "PostgreSQL moves it on every save: it maps to the row's xmin.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (database == "Sqlite" || database == "MySql")
    public const string VersionMovedBy = "AppDbContext adds 1 to it on every save.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string VersionMovedBy = "Your code moves it on every save.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>When the app applies the migrations itself.</summary>
    //#if (database == "Sqlite")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string AppliedWhen = "every time the app starts, in every environment";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public const string AppliedWhen = "when the app starts in Development";
    //#endif

    /// <summary>Where the server's migrations run, and who runs them there.</summary>
    public static readonly EfCoreMigrationPlace[] MigrationPlaces =
    [
        new("dev", BitIconName.LaptopSelected, "Your machine", "The app, as it starts", "MigrateAsync() in Program.cs"),
        new("tests", BitIconName.TestBeaker, "The tests", "The tests, for the first one that builds a test server", "TestsAssemblyInitializer.cs"),
        //#if (database == "Sqlite")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new("server", BitIconName.Server, "A server", "The app, as it starts", "MigrateAsync() in Program.cs, in every environment"),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#elif (aspire == true)
        new("server", BitIconName.Server, "A server", "The deployment, before the new version starts", "A one-shot migrations container, MigrateDatabaseAndExit=true"),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new("server", BitIconName.Server, "A server", "You, before each deployment", "bit migration bundle, then run efbundle there"),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (offlineDb == true)
        new("device", BitIconName.CellPhone, "A user's device", "The app on that device, as it starts", "AppOfflineDbContext.InitializeAsync, from its own migrations"),
        //#endif
    ];

    public static readonly BoardSource[] Sources =
    [
        new(DbContextFile),
        new(EntityFile),
        //#if (module == "Admin" || module == "Sales")
        new(OneSideFile),
        //#endif
        new(ConfigurationFile),
        new(ProgramFile),
        //#if (offlineDb == true)
        new(OfflineDbContextFile),
        //#endif
        new("bit migration --help")
    ];
}
