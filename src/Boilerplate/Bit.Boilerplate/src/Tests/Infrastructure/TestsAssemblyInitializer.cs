//+:cnd:noEmit
//#if (aspire == true)
using System.Text;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Aspire.Hosting.ApplicationModel;
//#endif
//#if (database  == 'Sqlite')
using Microsoft.Data.Sqlite;
//#endif
using Microsoft.AspNetCore.Builder;

namespace Boilerplate.Tests.Infrastructure;

/// <summary>
/// What every test server shares - the migrated database and what it runs on - started once, by the first
/// <see cref="AppTestServer"/> that builds rather than before the first test. A run whose tests build no server, such as
/// <c>dotnet test --filter TestCategory=FastTest</c>, starts nothing.
/// </summary>
[TestClass]
public partial class TestsAssemblyInitializer
{
    private static readonly Lazy<Task> start = new(() => Task.Run(Start));

    //#if (aspire == true)
    private static DistributedApplication? aspireApp;

    /// <summary>
    /// The running Aspire host, with real backing containers such as Redis, started on first use (See <see cref="RunAspireHost"/>).
    /// </summary>
    internal static DistributedApplication AspireApp
    {
        get
        {
            EnsureStarted();
            return aspireApp!;
        }
    }
    //#endif

    /// <summary>
    /// The connection strings the database was migrated with, for a server built outside Development (See
    /// <see cref="AppTestServer.EnvironmentName"/>), whose configuration has no appsettings.Development.json. All of them
    /// but smtp, whose sample there the app refuses outside Development.
    /// </summary>
    internal static IReadOnlyDictionary<string, string?> ConnectionStrings { get; private set; } = new Dictionary<string, string?>();

    /// <summary>
    /// Runs the start once, whichever test server asks first, and holds the others until it is done: the suite runs its
    /// tests in parallel, and <see cref="AppTestServer.Build"/>, which is synchronous, reads the connection strings it puts
    /// in the environment. A start that failed fails every server after it with the same exception. A test assembly that
    /// references this one gets the same start through its own servers.
    /// </summary>
    internal static void EnsureStarted() => start.Value.GetAwaiter().GetResult();

    private static async Task Start()
    {
        // The tests' servers start at once and block threads as they do, more than the pool of a small CI runner begins with.
        ThreadPool.SetMinThreads(100, 100);

        //#if (aspire == true)
        await RunAspireHost(CancellationToken.None);
        //#endif

        await using var testServer = new AppTestServer { WaitsForSharedStart = false };

        await testServer.Build().Start(CancellationToken.None);

        ConnectionStrings = testServer.ApiApp.Configuration.GetSection("ConnectionStrings").GetChildren()
            .Where(connectionString => connectionString.Key is not "smtp" && connectionString.Value is not null)
            .ToDictionary(connectionString => connectionString.Path, connectionString => connectionString.Value);
    }

    //#if (aspire == true)
    /// <summary>
    /// Aspire.Hosting.Testing executes the complete application, including dependencies like databases,
    /// closely mimicking a production environment. However, it has a limitation: backend services cannot
    /// be overridden in tests if needed, unlike <see cref="AppTestServer"/>. The code below runs the Aspire app
    /// without the server projects, retrieves the necessary connection strings (e.g., the database's), and passes
    /// them to <see cref="AppTestServer"/>, so a test can override services in the server projects.
    /// </summary>
    private static async Task RunAspireHost(CancellationToken cancellationToken)
    {
        // A hash of their own names the tests' containers and volumes apart from those of the app aspire start runs from this folder.
        var appHostSha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppContext.BaseDirectory.ToLowerInvariant())));

        var aspireAppBuilder = await DistributedApplicationTestingBuilder
            .CreateAsync<Program>([$"--AppHostSha={appHostSha}"], cancellationToken);

        foreach (var res in aspireAppBuilder.Resources.Where(r => r is ProjectResource or IResourceWithParent<ProjectResource>).ToList())
            aspireAppBuilder.Resources.Remove(res);

        // The following resources are not that much useful in tests and just add to the startup time, so we remove them from the application.
        // Matched by name because some of them (OtlpLoopbackResource) are internal types.
        string[] typeNamesToBeRemoved = [
            "OtlpLoopbackResource",
            //#if (database != 'Other' || redis == true)
            nameof(DbGateContainerResource),
            //#endif
        ];

        foreach (var res in aspireAppBuilder.Resources.Where(r => typeNamesToBeRemoved.Contains(r.GetType().Name)).ToList())
        {
            aspireAppBuilder.Resources.Remove(res);
        }

        var app = aspireApp = await aspireAppBuilder.BuildAsync(cancellationToken);

        await app.StartAsync(cancellationToken);

        foreach (var connectionString in aspireAppBuilder.Resources.OfType<IResourceWithConnectionString>())
        {
            Environment.SetEnvironmentVariable($"ConnectionStrings__{connectionString.Name}", await app.GetConnectionStringAsync(connectionString.Name, cancellationToken));
            // Running, finished, or in the error state, where a resource that couldn't set itself up stays.
            var state = (await app.ResourceNotifications.WaitForResourceAsync(connectionString.Name, e => e.Snapshot.State?.Style == KnownResourceStateStyles.Error
                || e.Snapshot.State?.Text is { } text && (text == KnownResourceStates.Running || KnownResourceStates.TerminalStates.Contains(text)), cancellationToken)).Snapshot.State!;

            if (state.Style == KnownResourceStateStyles.Error)
                throw new InvalidOperationException($"{connectionString.Name} couldn't start: {state.Text}");
        }

        using var healthBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        healthBudget.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await Task.WhenAll(aspireAppBuilder.Resources.OfType<IResourceWithConnectionString>()
                .Select(resource => app.ResourceNotifications.WaitForResourceHealthyAsync(resource.Name, healthBudget.Token)));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
        }
    }
    //#endif

    //#if (database  == 'Sqlite')
    // The app's SQLite database is file-based in every shipped configuration, so this keep-alive connection only
    // matters when ConnectionStrings__sqlite is overridden to an in-memory database (Mode=Memory), which lives
    // only as long as at least one connection to it stays open.
    private static SqliteConnection connection = null!;
    //#endif
    internal static async Task InitializeDatabase(WebApplication apiApp)
    {
        if (apiApp.Environment.IsDevelopment())
        {
            await using var scope = apiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            //#if (database  == 'Sqlite')
            //#if (IsInsideProjectTemplate == true)
            if (dbContext.Database.ProviderName!.EndsWith("Sqlite", StringComparison.InvariantCulture))
            {
                //#endif
                connection = new SqliteConnection(dbContext.Database.GetConnectionString());
                await connection.OpenAsync();
                //#if (IsInsideProjectTemplate == true)
            }
            //#endif
            //#endif
            await dbContext.Database.MigrateAsync();
            //#if (database  == 'Sqlite')
            //#if (IsInsideProjectTemplate == true)
            if (dbContext.Database.ProviderName!.EndsWith("Sqlite", StringComparison.InvariantCulture))
                //#endif
                // As the app does after it migrates (See Server.Api's Program): the tests write in parallel.
                await dbContext.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
            //#endif
            //#if (multitenant == true)
            await LiftTheSessionLimitOfTheSeededAdmins(dbContext);
            //#endif
        }
    }

    //#if (multitenant == true)
    /// <summary>
    /// A tenant's admin holds privileged access on a few devices at once, and each test that signs in as a seeded one is
    /// another device.
    /// </summary>
    private static async Task LiftTheSessionLimitOfTheSeededAdmins(AppDbContext dbContext)
    {
        var admins = await dbContext.Users
            .Where(user => (user.UserName == "willow-admin" || user.UserName == "summit-admin") && user.Claims.Any(claim => claim.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS) == false)
            .Select(user => user.Id)
            .ToArrayAsync();

        await dbContext.UserClaims.AddRangeAsync(admins.Select(adminId => new UserClaim
        {
            UserId = adminId,
            ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
            ClaimValue = AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture)
        }));

        await dbContext.SaveChangesAsync();
    }
    //#endif

    //#if (aspire == true)
    /// <summary>
    /// Stops the Aspire host, if a test server started it. A test assembly that references this one calls it from its own
    /// [AssemblyCleanup], since MSTest runs only the test assembly's.
    /// </summary>
    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        if (aspireApp is not null)
        {
            await aspireApp.StopAsync();
            await aspireApp.DisposeAsync();
            aspireApp = null;
        }
    }
    //#endif
}
