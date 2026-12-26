//+:cnd:noEmit
using System.Text;
using Boilerplate.Shared.Features.Diagnostic;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// The device's own telemetry context and runtime, plus what the api says about the request. Routable at
/// <see cref="PageUrls.Diagnostic"/>, which is not part of the app's navigation and not for search engines.
/// </summary>
public partial class DiagnosticReport
{
    /// <summary>
    /// Off in <see cref="AppDevToolsPanel"/>: the round trip sends a test push and a test SignalR message, so it
    /// only runs when asked for.
    /// </summary>
    [Parameter] public bool AutoRun { get; set; } = true;

    /// <summary>
    /// Set by <see cref="AppDevToolsPanel"/>, which shows the report in BevTools on top of whatever page is open: the
    /// report then leaves that page's title, description and head alone.
    /// </summary>
    [Parameter] public bool Embedded { get; set; }

    //#if (multitenant == true)
    /// <summary>Whose brand and settings the app shows now. The server's part of the report names the tenant it answers with.</summary>
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }

    private const string TenantIdKey = "TenantId";
    //#endif

    //#if (notification == true)
    /// <summary>Long enough for a subscription that is going to arrive, short enough not to hold up the report.</summary>
    private static readonly TimeSpan PushSubscriptionPatience = TimeSpan.FromSeconds(5);
    //#endif

    [AutoInject] private Clipboard clipboard = default!;
    //#if (signalR == true)
    [AutoInject] private AppHubConnection hubConnection = default!;
    //#endif
    [AutoInject] private ITelemetryContext telemetryContext = default!;
    [AutoInject] private IDiagnosticController diagnosticController = default!;
    //#if (notification == true)
    [AutoInject] private IPushNotificationService pushNotificationService = default!;
    //#endif
    [AutoInject] private ILogger<DiagnosticReport> logger = default!;

    private readonly List<string> serverLines = [];

    private Dictionary<string, object?> context = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        BuildContext();

        // On init rather than after first render, so a prerendered visit carries the answer in its html. The report
        // streams, and a stream is not kept in the prerender state, so the interactive pass asks again.
        if (AutoRun)
        {
            await Run();
        }
    }

    //#if (multitenant == true)
    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // The profile can come after the page, and changes as the user signs in or switches tenants.
        context[TenantIdKey] = TenantProfile?.Id;
    }
    //#endif

    private void BuildContext()
    {
        context = [];

        foreach (var (key, value) in telemetryContext.ToDictionary())
        {
            if (key is nameof(ITelemetryContext.PageUrl))
                continue;

            context[key] = value;
            //#if (multitenant == true)

            if (key is "ClientAppSessionId")
            {
                context[TenantIdKey] = TenantProfile?.Id;
            }
            //#endif
        }

        if (InPrerenderSession)
        {
            // Prerendering runs in the web server's process, so the reported platform would be the host's os - on an
            // anonymous page.
            context[nameof(ITelemetryContext.Platform)] = "Generic Server";
        }

        AddRuntime();
    }

    private void AddRuntime()
    {
        try
        {
            context[nameof(RuntimeFeature.IsDynamicCodeCompiled)] = RuntimeFeature.IsDynamicCodeCompiled;
            context[nameof(RuntimeFeature.IsDynamicCodeSupported)] = RuntimeFeature.IsDynamicCodeSupported;
            context["Is Aot"] = AppPlatform.IsAot;
            context["Privileged process"] = Environment.IsPrivilegedProcess;

            var gcConfiguration = GC.GetConfigurationVariables();

            if (gcConfiguration.TryGetValue("ServerGC", out var serverGC))
                context["ServerGC"] = serverGC;

            if (gcConfiguration.TryGetValue("ConcurrentGC", out var concurrentGC))
                context["ConcurrentGC"] = concurrentGC;
        }
        catch (Exception exp)
        {
            context["Runtime"] = $"Error while getting diagnostic data: {exp.Message}";
        }
    }

    private async Task Run()
    {
        serverLines.Clear();
        BuildContext();
        StateHasChanged();

        string? signalRConnectionId = null;
        string? pushNotificationSubscriptionDeviceId = null;

        //#if (signalR == true)
        try
        {
            signalRConnectionId = hubConnection.ConnectionId;
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Failed to get SignalR ConnectionId for diagnostic.");
        }
        //#endif

        //#if (notification == true)
        try
        {
            // Capped: subscribing raises the notification prompt, and safari leaves that pending until someone
            // answers it - taking the whole report below with it, for one line of it.
            pushNotificationSubscriptionDeviceId = (await pushNotificationService.GetSubscription(CurrentCancellationToken)
                .WaitAsync(PushSubscriptionPatience, CurrentCancellationToken))!.DeviceId;
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Failed to get Push Notification Subscription DeviceId for diagnostic.");
        }
        //#endif

        // Each section as the server finishes it: the test push and the test SignalR message can take a while, and the
        // rest of the report should not wait on them.
        await foreach (var line in diagnosticController.PerformDiagnostic(signalRConnectionId, pushNotificationSubscriptionDeviceId, CurrentCancellationToken))
        {
            serverLines.Add(line);
            StateHasChanged();
        }
    }

    //#if (signalR == true)
    /// <summary>
    /// Asks the same thing over the websocket instead of http, replacing the report. A websocket upgrade is its own
    /// path through a proxy, so any difference between the two is the finding; <c>Via:</c> says which is on screen.
    /// </summary>
    private async Task RunOverSignalR()
    {
        serverLines.Clear();
        BuildContext();
        StateHasChanged();

        // Throws with its own message when the connection is not up, which is what the user needs to be told anyway.
        serverLines.AddRange(await hubConnection.InvokeAsync<string[]>(SharedAppMessages.GetDiagnosticReport, CurrentCancellationToken));
    }
    //#endif

    private async Task Copy()
    {
        StringBuilder all = new();

        foreach (var (key, value) in context)
        {
            all.AppendLine($"{key}: {value}");
        }

        foreach (var line in serverLines)
        {
            all.AppendLine();
            all.AppendLine(line);
        }

        await clipboard.WriteText(all.ToString());
    }
}
