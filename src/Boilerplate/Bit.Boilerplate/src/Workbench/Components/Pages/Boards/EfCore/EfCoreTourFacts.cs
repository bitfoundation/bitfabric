//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>
/// How the project uses Entity Framework Core, stop by stop, read from the code each stop points at, in the template's
/// conditions of what each part describes.
/// </summary>
public static class EfCoreTourFacts
{
    public static readonly GuideStop Context = new("context", "AppDbContext", BitIconName.Database, "AppDbContext: one door to the database",
        "Every table the server reads or writes is a DbSet on AppDbContext.",
        [
            new GuideText("`AppDbContext` coordinates EF Core for the server's data. It extends `IdentityDbContext`, so users, roles, claims, logins and tokens come with it, and it keeps ASP.NET Core's data protection keys too."),
            new GuideVisual(EfCoreVisuals.Context),
            new GuideCode(EfCoreFacts.DbContext),
            new GuideList(
                "A `DbSet<T>` per table you query, like `dbContext.Categories`.",
                "`ApplyConfigurationsFromAssembly` applies every configuration class in the project, so you never register one.",
                "`ConfigureConcurrencyToken` makes every `long Version` a concurrency token, and a stale save becomes a conflict the user is told about.")
        ],
        new("context", "You added Brand.cs and BrandConfiguration.cs. What's left to do in AppDbContext?",
        [
            new("dbset", "Add a DbSet<Brand> Brands, to query dbContext.Brands", true, "That's all: the configuration is found on its own."),
            new("apply", "Apply BrandConfiguration in OnModelCreating", false, "ApplyConfigurationsFromAssembly already finds every configuration in the project."),
            new("save", "Handle Brand in SaveChanges", false, "SaveChanges already handles Version and UpdatedAt for every entity.")
        ]));

    public static readonly GuideStop Entities = new("entities", "Entities", BitIconName.Product, "Entities live with their feature",
        "An entity is a plain class; its feature's folder keeps it beside everything else about it.",
        [
            new GuideText("An entity's properties are its table's columns. Each feature keeps its entity next to its configuration, its mapper and its controller, so a change to a feature stays in one folder. Identity keeps its entities in `Models` and their configurations in `Configurations`."),
            new GuideCode(new("src/Server/Boilerplate.Server.Api/Features/", """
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
                """, [3, 4])),
            new GuideCode(EfCoreFacts.Category),
            new GuideCallout(false, "Entities never leave the server", "What the client sees is a DTO, like `CategoryDto` in `Shared/Features/Categories`, mapped from the entity by Mapperly.")
        ],
        new("where", "Your products need a brand. Where does Brand.cs go?",
        [
            new("features", "Server.Api/Features/Brands/", true, "Each feature keeps its entity, configuration, mapper and controller together, like Features/Categories.", IsCode: true),
            new("data", "Server.Api/Infrastructure/Data/", false, "That folder holds AppDbContext and the migrations, not the entities.", IsCode: true),
            new("shared", "Shared/Features/Brands/", false, "Shared reaches the client too: it gets BrandDto, never the entity.", IsCode: true)
        ]));

    public static readonly GuideStop Version = new("version", "Version", BitIconName.History, "Version: no lost updates",
        "A long Version on every entity that's updated stops two people overwriting each other.",
        [
            new GuideText("Two people open the same category, and both save. Without a guard the second save silently wins and the first edit is lost. So every entity that can be updated has a `long Version`, and AppDbContext makes each one a concurrency token."),
            new GuideVisual(EfCoreVisuals.Race),
            new GuideCode(new(EfCoreFacts.DbContextFile, """
                foreach (var property in entityType.GetProperties()
                    .Where(p => p.Name is "Version" && p.PropertyInfo?.PropertyType == typeof(long)))
                {
                    new PropertyBuilder(property).IsConcurrencyToken();
                }
                """, [2, 4])),
            new GuideList(
                "The client sends back the Version it read, in the DTO, and the row is matched on it.",
                EfCoreFacts.VersionMovedBy,
                "A save whose Version no longer matches throws, and the user gets a conflict to reload."),
            new GuideCallout(true, "Add it to every entity that's updated", "And to its DTO, or the client has nothing to send back.")
        ],
        new("version", "Two admins open the same category and both save. What happens to the second save?",
        [
            new("conflict", "It fails with a conflict", true, "Its Version no longer matches the row's, so the user is told to reload."),
            new("overwrite", "It overwrites the first one", false, "That's what Version prevents: every long Version is a concurrency token."),
            new("merge", "Both changes are merged", false, "EF Core never merges rows; the stale save is rejected.")
        ]));

    public static readonly GuideStop Nulls = new("nulls", "Nullability", BitIconName.Unknown, "Nullable on purpose",
        "A ? says a value can really be missing, and that isn't always where you'd expect.",
        [
            new GuideText("The project turns on C#'s nullable reference types. In an entity, two of the rules surprise people: a required string is still `string?`, and a related entity is nullable because it may not be loaded."),
            new GuideTable(["Property", "Declared as", "Can be null?", "Why"], [.. EfCoreFacts.Nullability.Select(row => new[] { row.Kind, $"`{row.Declaration.Replace("\n", " ")}`",row.IsNullable ? "Yes" : "No", row.Why })]),
            new GuideText("A product keeps its category's id, which is always set, and the category itself, which is there only once loaded:"),
            new GuideCode(EfCoreFacts.OneSide),
            new GuideText("EF Core never loads a related entity by itself. Ask for it with `Include`, in the same query:"),
            new GuideCode(new("A query in a controller", """
                // Category is null: related rows aren't loaded
                var product = await dbContext.Products.FirstAsync();

                // Category is loaded
                var product = await dbContext.Products.Include(p => p.Category).FirstAsync();
                """, [5]))
        ],
        new("include", "product.Category is null right after dbContext.Products.FirstAsync(). Why?",
        [
            new("include", "Related rows aren't loaded unless you Include them", true, "Products.Include(p => p.Category) loads it in the same query."),
            new("fk", "The category's id wasn't saved", false, "CategoryId is a Guid that is always set; only the navigation isn't loaded."),
            new("type", "Category should be declared without the ?", false, "That only hides it from the compiler; it would still be null.")
        ]));

    public static readonly GuideStop Configuration = new("configuration", "Configurations", BitIconName.Settings, "Configurations: rules the database keeps",
        "Indexes, keys and seed rows go in a configuration class beside the entity.",
        [
            new GuideText("What the database itself must hold, like a unique name, a key, a relationship or rows every copy starts with, goes in an `IEntityTypeConfiguration<T>` next to the entity, not in attributes or in the controller."),
            new GuideCode(EfCoreFacts.Configuration),
            new GuideList(
                "`HasIndex(...).IsUnique()` makes the database refuse a duplicate name, even from two requests at the same moment.",
                "`HasData(...)` seeds rows with fixed ids; the migration that adds them inserts them.",
                "Nothing to register: `ApplyConfigurationsFromAssembly` scans the project for every configuration.")
        ],
        new("unique", "Brand names must be unique. Where does that go?",
        [
            new("index", "builder.HasIndex(b => b.Name).IsUnique() in BrandConfiguration", true, "The database enforces it, even for two requests at the same moment.", IsCode: true),
            new("required", "[Required] on Name", false, "That stops a missing name, not a duplicate one."),
            new("controller", "A check in the controller before saving", false, "Two requests can both pass it; only the index holds.")
        ]));

    public static readonly GuideStop Migrations = new("migrations", "Migrations", BitIconName.Sync, "Migrations while you develop",
        "One command after each model change; the app applies it as it starts.",
        [
            //#if (database == "Sqlite")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("The project uses EF Core migrations from day one, and the app applies them every time it starts, in every environment. You never run `dotnet ef database update` or `Update-Database`."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#else
            new GuideText("The project uses EF Core migrations from day one. In Development the app applies them as it starts, so while you develop you never run `dotnet ef database update` or `Update-Database`. Only in Development, though: a deployed app never changes its own database."),
            //#endif
            new GuideVisual(EfCoreVisuals.Loop),
            new GuideCode(EfCoreFacts.Migrate),
            //#if (api == "Integrated")
            new GuideText("`Server.Web/Program.cs` does the same, and so do the tests, in `Tests/Infrastructure/TestsAssemblyInitializer.cs`."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("The tests do the same, in `Tests/Infrastructure/TestsAssemblyInitializer.cs`."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideCode(new("Terminal, in any folder of the project", """
                bit migration add AddBrands    # after a change to an entity or a configuration
                bit migration remove           # takes back the last one, until the database has it
                bit migration add Initial      # only in a project made without bit new
                """, [1])),
            new GuideList(
                "`bit new` adds the `Initial` migration to `Infrastructure/Data/Migrations/`. A project made any other way has none, and the app won't start until it does.",
                "`bit migration` runs `dotnet ef` with the `dotnet-ef` version that matches your EF Core packages, formats the new migration, and when it fails, shows the errors and the command to run again.",
                "No bit CLI yet? `dotnet tool install --global Bit.Cli --version 11.1.0-pre-01`, or run it once without installing: `dnx Bit.Cli --version 11.1.0-pre-01 -- migration add Initial`."),
            new GuideText("Wherever the code runs, something applies the migrations before the data is used:"),
            new GuideVisual(EfCoreVisuals.Places),
            new GuideCallout(true, "Changed the model and forgot the migration?", "The app stops at start with a \"pending model changes\" error until you add it.")
        ],
        new("pending", "You renamed a property, and now the app stops at start with \"pending model changes\". What fixes it?",
        [
            new("add", "bit migration add RenameBrandName", true, "The model changed without a migration; add it, and the next start applies it.", IsCode: true),
            new("update", "dotnet ef database update", false, "Nothing to apply yet: the migration for the change doesn't exist."),
            new("drop", "Delete the database", false, "The model still differs from the last migration, so the error comes back.")
        ]));

    //#if (database != "Sqlite")
    public static readonly GuideStop Deployed = new("deployed", "Deploying", BitIconName.Server, "Migrations on a deployed database",
        //#if (aspire == true)
        "The deployment applies them, before the new version starts.",
        [
            new GuideText("Before each deployment starts the new version, a one-shot `migrations` container runs the api's own image with `MigrateDatabaseAndExit=true`, against the database that deployment uses. The CI/CD guide shows the deployment around it."),
            new GuideVisual(EfCoreVisuals.Deploy),
            new GuideList(
                "A deployment that fails before any new container starts runs the `Down` of the migrations it applied.",
                "Once a new container has started it may have taken requests, so a later failure leaves the running version on the newer schema. Each migration has to keep the previous version working, and undoing it is a person's call.",
                "Deploying an older commit, or another branch to Test, runs the `Down` of the applied migrations it doesn't have, back to the last one both know."),
            new GuideCallout(true, "Ids decide the order, not merges", "EF Core undoes migrations in the order of their ids, which is the order they were added, not the order they reached `main`. A migration only one image has, before the one they go back to, stays applied, and the deployment warns about it: on Production when two branches reach `main` in another order than they added their migrations, and on Test also when two branches each add one and then merge a newer `main`. `DeploymentMigrations` has an example."),
            new GuideText("To apply them by hand, build a migrations bundle:"),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        "Nothing applies them for you: run a migrations bundle before each deployment.",
        [
            new GuideText("Nothing in this project applies migrations to a deployed database, so apply them before each deployment of the api, for example with a migrations bundle: one executable that holds them."),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
            new GuideCode(new("Terminal, in any folder of the project", """
                bit migration bundle --runtime linux-x64
                """, [1])),
            new GuideList(
                "It builds `efbundle` (`efbundle.exe` for a Windows runtime) in the `Boilerplate.Server.Api` folder. `--runtime` is the machine it will run on, `linux-x64` when you leave it out.",
                "Copy it into the deployed app's folder, where it finds the app's settings and certificate, and run it there before the new version starts.",
                "When the settings don't hold the production connection string, give it in the `ConnectionStrings__<name>` environment variable the app reads it from.")
        ],
        new("deploy", "Your AddBrands migration is merged. How does it reach a deployed database?",
        [
            //#if (aspire == true)
            new("container", "The deployment's migrations container applies it before the new version starts", true, "MigrateDatabaseAndExit=true runs the api's image once, against that deployment's database."),
            new("startup", "The app applies it as it starts there", false, "Only in Development; a deployed app never changes its own database."),
            new("manual", "Someone has to run dotnet ef database update on the server", false, "The deployment does it; a bundle is only for applying them by hand.")
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new("bundle", "You run efbundle there, before the new version starts", true, "bit migration bundle builds it; nothing else in the project applies them."),
            new("startup", "The app applies it as it starts there", false, "Only in Development; a deployed app never changes its own database."),
            new("deploy", "The CD pipeline applies it", false, "Without .NET Aspire, the project's deployment doesn't touch the database.")
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
        ]));
    //#endif

    //#if (offlineDb == true)
    public static readonly GuideStop Offline = new("offline", "Offline database", BitIconName.CellPhone, "A database on every device",
        "Each client keeps its own database, so the app works offline; only migrations change it.",
        [
            new GuideText("Each client, a browser, a phone or a desktop app, keeps its own database on the device, independent of the server's. It's `AppOfflineDbContext`, on [bit Bsqlite](https://bsqlite.bitplatform.dev), EF Core over SQLite in the browser."),
            new GuideCode(EfCoreFacts.OfflineDbContext),
            new GuideCallout(true, "As many databases as devices", "Nobody can fix millions of them by hand, so never `EnsureCreatedAsync()`: only migrations change them, applied as the app starts, and users keep their data."),
            new GuideCode(new("Terminal, in any folder of the project", """
                bit migration add AddNotes --offline     # also rebuilds the compiled model
                bit migration remove --offline
                bit migration optimize                   # the compiled model alone
                """, [1])),
            new GuideList(
                "Outside Development the app needs the context's compiled model, and refuses to start without it; `--offline` regenerates it with each migration.",
                "In Visual Studio instead: `Server.Web` as the startup project, `Client.Core` as the default project, then `Add-Migration Name -OutputDir Infrastructure\\Data\\Migrations -Context AppOfflineDbContext`, then `Optimize-DbContext`.",
                "Build the solution first, and never run `Update-Database` for it."),
            new GuideText("`SyncService` keeps the device's rows in step with the server's, through CommunityToolkit.Datasync. A table that syncs has four parts:"),
            new GuideTable(["Part", "What it must be", "Example"],
            [
                ["Entity", "inherits `RepositoryControlledEntityTableData`", "`Features/Todo/TodoItem.cs`"],
                ["DTO", "inherits `BaseDtoTableData`", "`Shared/Features/Todo/TodoItemDto.cs`"],
                ["Controller", "inherits `TableController`", "`Features/Todo/TodoItemTableController.cs`"],
                ["Repository", "implements `IRepository<TDto>`, wrapping an `EntityTableRepository<TEntity>` and mapping at the boundary", "`TodoItemTableRepository`, in the same file"]
            ]),
            new GuideCallout(true, "Who owns a row", "The controller's by-id reads, replaces and deletes go straight to the repository and skip `AsQueryableAsync`, the only place that filters on `UserId`. The shipped repository leaves it so on purpose: a device may push changes queued while another user had it. If your app has no such case, add the ownership check in the wrapper, the only place it can live."),
            new GuideText("Advanced configuration, compiled models, and debugging or downloading the database in the browser are in `Client.Core/Infrastructure/Data/README.md`.")
        ],
        new("offline", "You add a column to TodoItemDto for the offline database. What do you run?",
        [
            new("offline", "bit migration add AddNotes --offline", true, "It adds the migration to AppOfflineDbContext and rebuilds its compiled model.", IsCode: true),
            new("server", "bit migration add AddNotes", false, "That one changes the server's AppDbContext."),
            new("ensure", "Nothing: EnsureCreated rebuilds it", false, "Each device keeps its data; only a migration changes it without losing any.")
        ]));
    //#endif

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Context,
        Entities,
        Version,
        Nulls,
        Configuration,
        Migrations,
        //#if (database != "Sqlite")
        Deployed,
        //#endif
        //#if (offlineDb == true)
        Offline,
        //#endif
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Database, "AppDbContext has a DbSet per table and finds every configuration by itself."),
        new(BitIconName.Product, "An entity lives in its feature's folder and never leaves the server; the client gets its DTO."),
        new(BitIconName.History, "A long Version on every entity that's updated, and its DTO, so no save is lost."),
        new(BitIconName.Unknown, "string? with [Required], a nullable \"one\" side, a \"many\" side set to []."),
        new(BitIconName.Settings, "Indexes, keys and seed rows go in the entity's configuration class."),
        new(BitIconName.Sync, $"bit migration add <Name> after each model change; it's applied {EfCoreFacts.AppliedWhen}.")
    ];
}
