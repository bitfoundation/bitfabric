using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace Bit.Fabric.Tests.Infrastructure;

/// <summary>
/// What every test server shares - the migrated database and what it runs on - started once, by the first
/// <see cref="AppTestServer"/> that builds rather than before the first test. A run whose tests build no server, such as
/// <c>dotnet test --filter TestCategory=FastTest</c>, starts nothing.
/// </summary>
[TestClass]
public partial class TestsAssemblyInitializer
{
    private static readonly Lazy<Task> start = new(() => Task.Run(Start));

    private static DistributedApplication? aspireApp;

    /// <summary>
    /// The running Aspire host - with real backing containers such as Redis - started on first use (See <see cref="RunAspireHost"/>).
    /// </summary>
    internal static DistributedApplication AspireApp
    {
        get
        {
            EnsureStarted();
            return aspireApp!;
        }
    }

    /// <summary>
    /// Runs the start once, whichever test server asks first, and holds the others until it is done: the suite runs its
    /// tests in parallel, and <see cref="AppTestServer.Build"/>, which is synchronous, reads the connection strings it puts
    /// in the environment. A start that failed fails every server after it with the same exception.
    /// </summary>
    internal static void EnsureStarted() => start.Value.GetAwaiter().GetResult();

    private static async Task Start()
    {
        await RunAspireHost(CancellationToken.None);

        await using var testServer = new AppTestServer { WaitsForSharedStart = false };

        await testServer.Build().Start(CancellationToken.None);

        await InitializeDatabase(testServer);
    }

    /// <summary>
    /// Aspire.Hosting.Testing executes the complete application, including dependencies like databases,
    /// closely mimicking a production environment. However, it has a limitation: backend services cannot
    /// be overridden in tests if needed, unlike <see cref="AppTestServer"/>. The code below runs the Aspire app
    /// without the server projects, retrieves the necessary connection strings (e.g., the database's), and passes
    /// them to <see cref="AppTestServer"/>, so a test can override services in the server projects.
    /// </summary>
    private static async Task RunAspireHost(CancellationToken cancellationToken)
    {
        var aspireAppBuilder = await DistributedApplicationTestingBuilder
            .CreateAsync<Program>(cancellationToken);

        foreach (var res in aspireAppBuilder.Resources.Where(r => r is ProjectResource or IResourceWithParent<ProjectResource>).ToList())
            aspireAppBuilder.Resources.Remove(res);

        // The following resources are not that much useful in tests and just add to the startup time, so we remove them from the application.
        // Matched by name because some of them (OtlpLoopbackResource) are internal types.
        string[] typeNamesToBeRemoved = [
            "OtlpLoopbackResource",
            nameof(DbGateContainerResource),
        ];

        foreach (var res in aspireAppBuilder.Resources.Where(r => typeNamesToBeRemoved.Contains(r.GetType().Name)).ToList())
        {
            aspireAppBuilder.Resources.Remove(res);
        }

        // The Lighthouse service is built from its Dockerfile, Chrome included, which would cost every run minutes; the tests
        // stand in for it (See FakeLighthouse).
        foreach (var res in aspireAppBuilder.Resources.Where(r => r.Name is "lighthouse").ToList())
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

    private static async Task InitializeDatabase(AppTestServer testServer)
    {
        if (testServer.ApiApp.Environment.IsDevelopment())
        {
            await using var scope = testServer.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync();
        }
    }

    /// <summary>Stops the Aspire host, if a test server started it.</summary>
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
}
