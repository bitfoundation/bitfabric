using Bit.BevTools;

namespace Bit.Fabric.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// The app's part of bit BevTools, for both ways it runs: registered at startup (Development, Test and Blazor Hybrid) and
/// attached on demand everywhere else. IClientCoreServiceCollectionExtensions hands it to the loader through a lambda
/// (BevToolsLoaderOptions.ConfigureBevTools), so the startup code names no Bit.BevTools type and this runs only once
/// Bit.BevTools is loaded.
/// </summary>
/// <remarks>
/// Public, and safe to be: it only names Bit.BevTools types in its members. A public type of this assembly whose base type
/// or interface lives in Bit.BevTools would break the router's start before a lazily loaded Bit.BevTools.wasm is there,
/// which is why <see cref="AppDevToolsPanel"/> is a plain component of the app.
/// </remarks>
public static class AppBevTools
{
    /// <summary>The app's own panel, which BevTools opens on unless asked for another one (See AppDevTools).</summary>
    public const string AppPanelId = "app";

    /// <summary>What the app's status page says now (See <see cref="AppStatusPagePanel"/>).</summary>
    public const string StatusPanelId = "status";

    /// <summary>Which features this user can use now (See <see cref="AppFeaturesPanel"/>).</summary>
    public const string FeaturesPanelId = "features";

    public static void Configure(BevToolsOptions options)
    {
        // Before BevTools' other extension panels, so they are the first tabs after the built-in ones.
        options.AddPanel<AppDevToolsPanel>(AppPanelId, "App", order: 0);
        options.AddPanel<AppStatusPagePanel>(StatusPanelId, "Status", order: 1);
        options.AddPanel<AppFeaturesPanel>(FeaturesPanelId, "Features", order: 2);
        // Belemetry's Support panel: the session's diagnostic timeline, its exception groups and a support bundle.
        options.AddBelemetry();
    }
}
