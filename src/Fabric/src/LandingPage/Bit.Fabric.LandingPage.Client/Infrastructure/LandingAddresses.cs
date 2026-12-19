namespace Bit.Fabric.LandingPage.Client.Infrastructure;

/// <summary>
/// The addresses the site leads to: the web app, where everything that needs a sign-in is, from the <c>WebAppUrl</c> setting,
/// and the api, from <c>ServerAddress</c>; app.bitfabric.co and api.bitfabric.co unless they're set.
/// </summary>
public sealed class LandingAddresses(IConfiguration configuration)
{
    /// <summary>The web app's address.</summary>
    public Uri App { get; } = Read(configuration, "WebAppUrl") ?? new("https://app.bitfabric.co/");

    /// <summary>The api's address, where bit Fabric's public MCP server and its assistant are too.</summary>
    public Uri Api { get; } = Read(configuration, "ServerAddress") ?? new("https://api.bitfabric.co/");

    /// <summary>A page of the app, such as its sign-in or its settings, at the app's own address.</summary>
    public string InApp(string path) => new Uri(App, path.TrimStart('/')).ToString();

    private static Uri? Read(IConfiguration configuration, string key)
        => Uri.TryCreate(configuration[key], UriKind.Absolute, out var address) ? address : null;
}
