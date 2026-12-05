//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>A few lines of the project's code, the file they come from and the lines that matter, from 1.</summary>
public sealed record EfCoreExcerpt(string File, string Code, int[] Highlight);

/// <summary>A kind of property, how the project declares it, and why, for the nullability table.</summary>
public sealed record EfCoreNullability(string Kind, string Declaration, bool IsNullable, string Why);

/// <summary>
/// A question that asks what the reader would do, and its options: each wrong one is a real misconception, and says why when
/// picked.
/// </summary>
public sealed record EfCoreCheck(string Id, string Question, EfCoreOption[] Options);

/// <summary>An answer to a check: its text, short or code, whether it is right, and why, in a line.</summary>
public sealed record EfCoreOption(string Id, string Text, bool IsRight, string Why, bool IsCode = false);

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
    public const string CategoryFile = "src/Server/Boilerplate.Server.Api/Features/Categories/Category.cs";
    public const string ProductFile = "src/Server/Boilerplate.Server.Api/Features/Products/Product.cs";
    public const string ConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryConfiguration.cs";
    public const string ProgramFile = "src/Server/Boilerplate.Server.Api/Program.cs";
    public const string MigrationsFolder = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/Migrations/";

    public static readonly EfCoreExcerpt DbContext = new(DbContextFile, """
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

    public static readonly EfCoreExcerpt Category = new(CategoryFile, """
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

    public static readonly EfCoreExcerpt OneSide = new(ProductFile, """
        [ForeignKey(nameof(CategoryId))]
        public Category? Category { get; set; }

        public Guid CategoryId { get; set; }
        """, [2]);

    public static readonly EfCoreExcerpt Configuration = new(ConfigurationFile, """
        public partial class CategoryConfiguration : IEntityTypeConfiguration<Category>
        {
            public void Configure(EntityTypeBuilder<Category> builder)
            {
                builder.HasIndex(p => p.Name).IsUnique();

                builder.HasData(
                    new() { Id = Guid.Parse("31d78bd0-..."), Name = "Ford", Color = "#FFCD56", Version = 1 },
                    new() { Id = Guid.Parse("582b8c19-..."), Name = "Nissan", Color = "#FF6384", Version = 1 });
            }
        }
        """, [5, 7, 8, 9]);

    //#if (database == "Sqlite")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly EfCoreExcerpt Migrate = new(ProgramFile, """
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
    public static readonly EfCoreExcerpt Migrate = new(ProgramFile, """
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

    public static readonly EfCoreExcerpt OfflineDbContext = new(OfflineDbContextFile, """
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

    public static readonly EfCoreNullability[] Nullability =
    [
        new("Required string", "[Required, MaxLength(64)]\npublic string? Name { get; set; }", true, "The object exists before its values do: [Required] is the rule, string? is honest about the moment before it."),
        new("The \"one\" side", "public Category? Category { get; set; }", true, "It's null until you load it with Include."),
        new("The \"many\" side", "public IList<Product> Products { get; set; } = [];", false, "Never null, so Add and foreach need no check."),
        new("Value type", "public Guid Id { get; set; }", false, "It always has a value, Guid.Empty at worst."),
        new("Optional value", "public DateTimeOffset? BirthDate { get; set; }", true, "null means \"not given\".")
    ];

    /// <summary>Where the server's migrations run, and who runs them there.</summary>
    public static readonly EfCoreMigrationPlace[] MigrationPlaces =
    [
        new("dev", BitIconName.LaptopSelected, "Your machine", "The app, as it starts", "MigrateAsync() in Program.cs"),
        new("tests", BitIconName.TestBeaker, "The tests", "The tests, before the first one runs", "TestsAssemblyInitializer.cs"),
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
        new(CategoryFile),
        new(ProductFile),
        new(ConfigurationFile),
        new(ProgramFile),
        //#if (offlineDb == true)
        new(OfflineDbContextFile),
        //#endif
        new("bit migration --help")
    ];
}
