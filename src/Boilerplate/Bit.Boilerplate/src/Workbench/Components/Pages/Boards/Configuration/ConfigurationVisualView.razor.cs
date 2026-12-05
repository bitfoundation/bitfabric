namespace Boilerplate.Workbench.Components.Pages.Boards.Configuration;

/// <summary>A visual among the Configuration guide's text (<see cref="ConfigurationVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ConfigurationVisualView
{
    private const string Development = nameof(Development);
    private const string Production = nameof(Production);

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private string hostKey = ConfigurationFacts.Hosts[0].Key;
    private string environment = Development;

    private ConfigurationHost Host => ConfigurationFacts.Hosts.FirstOrDefault(host => host.Key == hostKey) ?? ConfigurationFacts.Hosts[0];

    private bool IsDevelopment => environment is Development;

    private bool IsOff(ConfigurationLayer layer) => layer.Kind is ConfigurationLayerKind.DevelopmentOnly && IsDevelopment is false;

    private string SourceOf(ConfigurationLayer layer) => layer.Source.Replace("{environment}", environment, StringComparison.Ordinal);

    private static string KindOf(ConfigurationLayer layer) => layer.Kind switch
    {
        ConfigurationLayerKind.EnvironmentFile => "env",
        ConfigurationLayerKind.DevelopmentOnly => "dev",
        ConfigurationLayerKind.Runtime => "runtime",
        _ => "file"
    };

    private string LogLevel => IsDevelopment ? "Information" : "Warning";

    private string LogLevelFrom => IsDevelopment ? "Shared/appsettings.Development.json" : "Shared/appsettings.json";
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ConfigurationVisuals
{
    /// <summary>An app's or a server's sources of configuration, in its order, for the environment picked.</summary>
    public const string Stack = "stack";

    /// <summary>The settings classes, each under the one it extends.</summary>
    public const string Classes = "classes";
}
