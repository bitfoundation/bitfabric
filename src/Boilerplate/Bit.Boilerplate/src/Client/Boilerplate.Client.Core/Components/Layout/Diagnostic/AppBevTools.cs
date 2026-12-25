using Bit.BevTools;
using Boilerplate.Client.Core.Infrastructure.Services.DiagnosticLog;

namespace Boilerplate.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// The app's part of bit BevTools. Nothing of BevTools is registered at startup, so nothing here may be called before
/// <see cref="AppDevTools"/> has loaded Bit.BevTools; the constants may.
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

    /// <summary>BevTools itself, to render once <see cref="Open"/> has attached it.</summary>
    public static RenderFragment Panel => static builder =>
    {
        builder.OpenComponent<BevToolsPanel>(0);
        builder.CloseComponent();
    };

    /// <summary>Opens BevTools on a panel, attaching it to the running app the first time.</summary>
    public static void Open(IServiceProvider services, string panelId, string? query)
    {
        var attachedNow = false;

        var session = BitBevTools.Attach(services, options =>
        {
            Configure(options);
            attachedNow = true;
        });

        if (attachedNow)
        {
            ShowEarlierLogs(session);
        }

        session.Ui.Open(panelId, query);
    }

    public static void Configure(BevToolsOptions options)
    {
        // BevTools stays off on Blazor Server outside Development otherwise; AppDevTools has checked the user by now.
        options.Enabled = true;
        options.Ui.ShowBadge = false;
        // Before BevTools' other extension panels, so they are the first tabs after the built-in ones.
        options.AddPanel<AppDevToolsPanel>(AppPanelId, "App", order: 0);
        options.AddPanel<AppStatusPagePanel>(StatusPanelId, "Status", order: 1);
        options.AddPanel<AppFeaturesPanel>(FeaturesPanelId, "Features", order: 2);
        // Belemetry's Support panel: the session's diagnostic timeline, its exception groups and a support bundle.
        options.AddBelemetry();
    }

    /// <summary>
    /// A support session opens BevTools after the problem, and its Logs and Errors panels start empty: what the app logged
    /// until then goes to the Timeline panel.
    /// </summary>
    private static void ShowEarlierLogs(BevToolsSession session)
    {
        foreach (var log in DiagnosticLogger.Store)
        {
            session.TimelineApi.Record(new()
            {
                Timestamp = log.CreatedOn,
                StartTicks = Stopwatch.GetTimestamp() - (long)((DateTimeOffset.UtcNow - log.CreatedOn).TotalSeconds * Stopwatch.Frequency),
                Kind = BevToolsEventKind.Log,
                Category = "log",
                Title = $"{log.Category}: {log.Message}",
                Detail = log.ExceptionString,
                Severity = log.Level switch
                {
                    >= LogLevel.Error => BevToolsSeverity.Error,
                    LogLevel.Warning => BevToolsSeverity.Warning,
                    _ => BevToolsSeverity.Info
                }
            });
        }
    }
}
