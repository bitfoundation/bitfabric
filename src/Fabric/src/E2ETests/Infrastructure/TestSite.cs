namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// The deployment under test and its accounts: <c>appsettings.json</c>, which is Test's, then the file of the environment
/// <c>TestSite:Environment</c> names, such as <c>TestSite.Production.json</c> for the environment variable
/// <c>TestSite__Environment=Production</c>, then this project's user secrets (<c>bit-fabric-test-site</c>), then
/// environment variables such as <c>TestSite__WebApp</c>. Not <c>appsettings.Production.json</c>, which would read as the
/// settings of a deployed project (See EnvironmentParityTests).
/// </summary>
public static class TestSite
{
    /// <summary>bitfabric.co's own hosts, where only the tests of <see cref="TestCategories.ReadOnly"/> run.</summary>
    private static readonly string[] productionHosts = ["bitfabric.co", "www.bitfabric.co", "app.bitfabric.co", "api.bitfabric.co", "windows.bitfabric.co"];

    /// <summary>The id of bitfabric.co's Production apps, which talk to Production whatever the addresses above say.</summary>
    private const string productionAppId = "co.bitfabric.app";

    private static readonly string[] addressKeys = ["TestSite:WebApp", "TestSite:Api", "TestSite:LandingPage", "TestSite:WindowsUpdateFeed"];

    /// <summary>The categories a test needs to run against Production: it neither signs in nor changes data, or it never reaches the deployment.</summary>
    private static readonly string[] productionCategories = [TestCategories.ReadOnly, TestCategories.Unit];

    public static IConfiguration Configuration { get; } = Load();

    public static Uri WebApp { get; } = Address("TestSite:WebApp");

    public static Uri Api { get; } = Address("TestSite:Api");

    /// <summary>bitfabric.co's own site, the landing page, apart from the app and calling the app's api.</summary>
    public static Uri LandingPage { get; } = Address("TestSite:LandingPage");

    /// <summary>The web app's origin as the api's CORS and X-Origin checks spell it, without the trailing slash.</summary>
    public static string WebAppOrigin => WebApp.GetLeftPart(UriPartial.Authority);

    /// <summary>The id every native app of the deployment is built with: the Windows app's and the Android app's.</summary>
    public static string AppId => Configuration["TestSite:AppId"] is { Length: > 0 } appId ? appId
        : throw new InvalidOperationException("'TestSite:AppId' is not configured.");

    /// <summary>The environment the deployment and its native apps are built for, as its <c>/dev-mcp</c> reports it.</summary>
    public static string Environment => Configuration["TestSite:Environment"] is { Length: > 0 } environment ? environment
        : throw new InvalidOperationException("'TestSite:Environment' is not configured.");

    public static Uri WindowsUpdateFeed { get; } = Address("TestSite:WindowsUpdateFeed");

    /// <summary>The White-labeling card's demo, which Production serves, so its test only reads it (See appsettings.json).</summary>
    public static Uri WhiteLabelStatusPage { get; } = Address("TestSite:WhiteLabelStatusPage");

    /// <summary>
    /// Null while <c>TestSite:Android</c> is off, which skips every Android test: the one switch that turns them on
    /// (See appsettings.json).
    /// </summary>
    public static string? AndroidAppId => Configuration.GetValue<bool>("TestSite:Android") ? AppId : null;

    public static bool IsProduction { get; } = NamesProduction(Configuration);

    public static Uri Page(string path) => new(WebApp, path.TrimStart('/'));

    /// <summary>
    /// <c>appsettings.json</c>, then the file of the environment it, an environment variable or the user secrets name, so
    /// one setting moves the run to another environment.
    /// </summary>
    private static IConfiguration Load()
    {
        var environment = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddUserSecrets(typeof(TestSite).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build()["TestSite:Environment"];

        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"TestSite.{environment}.json", optional: true)
            .AddUserSecrets(typeof(TestSite).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
    }

    /// <summary>Whether any address, the app id or the environment of <paramref name="configuration"/> is bitfabric.co's Production.</summary>
    public static bool NamesProduction(IConfiguration configuration)
    {
        return addressKeys.Any(key => productionHosts.Contains(Address(configuration, key).Host, StringComparer.OrdinalIgnoreCase))
            || string.Equals(configuration["TestSite:AppId"], productionAppId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(configuration["TestSite:Environment"], "Production", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Called before every test: against Production, a test that signs in or changes data is stopped before it starts.</summary>
    public static void EnsureMayRun(IEnumerable<string> categories) => EnsureMayRun(Configuration, categories);

    /// <inheritdoc cref="EnsureMayRun(IEnumerable{string})"/>
    public static void EnsureMayRun(IConfiguration configuration, IEnumerable<string> categories)
    {
        if (NamesProduction(configuration) && categories.Intersect(productionCategories, StringComparer.OrdinalIgnoreCase).Any() is false)
            throw new InvalidOperationException($"This run is against bitfabric.co's Production, where only the tests of the {TestCategories.ReadOnly} category run: the others sign in or change data (See RunTests.bat).");
    }

    private static Uri Address(string key) => Address(Configuration, key);

    private static Uri Address(IConfiguration configuration, string key)
    {
        var value = configuration[key] is { Length: > 0 } configured ? configured
            : throw new InvalidOperationException($"'{key}' is not configured (See appsettings.json).");

        return new Uri(value.EndsWith('/') ? value : $"{value}/");
    }
}
