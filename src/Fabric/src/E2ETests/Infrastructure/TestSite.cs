namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// The deployment under test and its accounts: <c>appsettings.json</c>, then this project's user secrets
/// (<c>bit-fabric-test-site</c>), then environment variables such as <c>TestSite__WebApp</c>.
/// </summary>
public static class TestSite
{
    /// <summary>bitfabric.co's own hosts: these tests sign in, sign up and change what they touch.</summary>
    private static readonly string[] productionHosts = ["bitfabric.co", "www.bitfabric.co", "api.bitfabric.co", "windows.bitfabric.co"];

    /// <summary>The id of bitfabric.co's Production apps, which talk to Production whatever the addresses above say.</summary>
    private const string productionAppId = "co.bitfabric.app";

    public static IConfiguration Configuration { get; } = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .AddUserSecrets(typeof(TestSite).Assembly, optional: true)
        .AddEnvironmentVariables()
        .Build();

    public static Uri WebApp { get; } = Address("TestSite:WebApp");

    public static Uri Api { get; } = Address("TestSite:Api");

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

    public static Uri Page(string path) => new(WebApp, path.TrimStart('/'));

    /// <summary>Called before any test: an address or an app id that is Production's stops the whole run.</summary>
    public static void EnsureNotProduction()
    {
        foreach (var address in (Uri[])[WebApp, Api, WindowsUpdateFeed])
        {
            if (productionHosts.Contains(address.Host, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{address} is bitfabric.co's Production. These tests sign in and change data, so they run against Test only (See appsettings.json).");
        }

        if (string.Equals(AppId, productionAppId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{AppId} is the id of bitfabric.co's Production apps. These tests sign in and change data, so they run against Test only (See appsettings.json).");
    }

    private static Uri Address(string key)
    {
        var value = Configuration[key] is { Length: > 0 } configured ? configured
            : throw new InvalidOperationException($"'{key}' is not configured (See appsettings.json).");

        return new Uri(value.EndsWith('/') ? value : $"{value}/");
    }
}
