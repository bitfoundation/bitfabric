namespace Boilerplate.Workbench.Components.Pages.Boards.ServiceRegistration;

/// <summary>A visual among the dependency injection guide's text (<see cref="ServiceRegistrationVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ServiceRegistrationVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private string hostKey = ServiceRegistrationFacts.Hosts[0].Key;

    private string lifetime = ServiceRegistrationScopes.Sessioned;

    private ServiceChainHost Host => ServiceRegistrationFacts.Hosts.First(host => host.Key == hostKey);

    private static string LayerName(string layer) => layer switch
    {
        ServiceRegistrationFacts.SharedLayer => "Shared",
        ServiceRegistrationFacts.ClientLayer => "Client.Core",
        ServiceRegistrationFacts.ServerLayer => "server",
        ServiceRegistrationFacts.PlatformLayer => "one platform",
        _ => "this app"
    };
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ServiceRegistrationVisuals
{
    /// <summary>The registrations an app runs as it starts, nested as they call each other, for the app the reader picks.</summary>
    public const string Chain = "chain";

    /// <summary>Where each app has its scopes, and how many copies of a service each lifetime gives them.</summary>
    public const string Scopes = "scopes";
}

/// <summary>A scope of an app, and the copy of the service it gets.</summary>
public sealed record ServiceScopeCopy(string Scope, int Copy);

/// <summary>Where an app runs, its scopes under the lifetime picked, whether that's right, and why.</summary>
public sealed record ServiceScopeHost(string Name, ServiceScopeCopy[] Copies, bool IsRight, string Why);

/// <summary>The lifetimes the scopes visual compares, and what each gives every kind of app, for PubSubService.</summary>
public static class ServiceRegistrationScopes
{
    public const string Singleton = "AddSingleton";
    public const string Scoped = "AddScoped";
    public const string Sessioned = "AddSessioned";

    public static readonly string[] Lifetimes = [Singleton, Scoped, Sessioned];

    public static ServiceScopeHost[] For(string lifetime) => lifetime switch
    {
        Singleton =>
        [
            new("Blazor Server and prerendering", [new("User A's app", 1), new("User B's app", 1)], false, "One copy on the server for every user: B gets A's messages."),
            new("Blazor WebAssembly", [new("The browser tab's app", 1)], true, "One app, one copy."),
            new("MAUI, Linux and Windows Forms", [new("The native app", 1), new("The WebView's pages", 1)], true, "The native app and the pages share one copy.")
        ],
        Scoped =>
        [
            new("Blazor Server and prerendering", [new("User A's app", 1), new("User B's app", 2)], true, "Each user's app has its own."),
            new("Blazor WebAssembly", [new("The browser tab's app", 1)], true, "One app, one copy."),
            new("MAUI, Linux and Windows Forms", [new("The native app", 1), new("The WebView's pages", 2)], false, "Two copies: the native app never hears the pages' messages.")
        ],
        _ =>
        [
            new("Blazor Server and prerendering", [new("User A's app", 1), new("User B's app", 2)], true, "Scoped here: each user's app has its own."),
            new("Blazor WebAssembly", [new("The browser tab's app", 1)], true, "Scoped here: one app, one copy."),
            new("MAUI, Linux and Windows Forms", [new("The native app", 1), new("The WebView's pages", 1)], true, "A singleton here: the native app and the pages share one.")
        ]
    };
}
