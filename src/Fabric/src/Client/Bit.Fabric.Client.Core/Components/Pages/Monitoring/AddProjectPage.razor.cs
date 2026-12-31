using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>
/// Adding a project by its address (bitfabric-internal/specs/monitoring.md, Connecting a project): the app says where its
/// health report is, then the customer approves bit Fabric in their own app. The approval opens beside this page, in a
/// popup or a new tab on the web and in the system browser in the native apps, and its answer comes back the way external
/// sign-in's does, so this page never reloads (bitfabric-internal/specs/monitoring.md, The approval opens beside the page).
/// When the browser blocked the popup, the approval runs in this tab, and its answer comes back to this page's callback
/// address instead. Either way the page goes on to its last step (See ProjectConnected).
/// </summary>
public partial class AddProjectPage
{
    private string? address;
    private string? name;
    private bool isProbing;
    private bool isStarting;
    private bool isWaitingForApproval;
    private string? copied;
    private string? connectError;
    private AddressProbeResultDto? probe;
    private Action? unsubscribe;
    private BitButton approveButton = default!;

    [AutoInject] private IMonitoringsController monitoringsController = default!;
    [AutoInject] private Clipboard clipboard = default!;
    [AutoInject] private ILocalHttpServer localHttpServer = default!;
    [AutoInject] private IExternalNavigationService externalNavigationService = default!;

    [Parameter, SupplyParameterFromQuery(Name = "state")] public string? State { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "code")] public string? Code { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "error")] public string? Error { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "iss")] public string? Iss { get; set; }

    /// <summary>The project just connected, whose first checks the page shows (See ProjectConnected); in the address, so a refresh keeps it.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "connected")] public Guid? Connected { get; set; }

    /// <summary>The app's address, from Settings' "Reconnect as someone else", looked for at once.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "address")] public string? Address { get; set; }

    /// <summary>The project the environment joins, from its page's "Add an environment"; empty for a new project.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "project")] public Guid? ProjectId { get; set; }

    /// <summary>The environment to reconnect, from its Reconnect button; empty when adding one.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "monitoring")] public Guid? MonitoringId { get; set; }

    [AutoInject] private Bit.Fabric.Shared.Features.Projects.IProjectsController projectsController = default!;

    /// <summary>The project the environment joins, by its name; null for a new project.</summary>
    private Bit.Fabric.Shared.Features.Projects.Dtos.ProjectDto? joining;

    /// <summary>
    /// The one the app says it is, once found; before that, and for an app that doesn't say, Production, unless the project
    /// has it: then Test, then Staging (bitfabric-internal/specs/monitoring.md).
    /// </summary>
    private string? environment;

    private static readonly string[] environmentChoices = ["Production", "Test", "Staging"];

    private bool IsCallback => string.IsNullOrEmpty(State) is false;

    private static string BackIcon => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitIconName.Forward : BitIconName.Back;

    private const string UpgradePrompt = "Upgrade this project to the newest bit platform release with the template-diff skill, then run the build and the tests, and check that the app answers at /.well-known/bit-app/v1.json.";

    /// <summary>A reconnect and a new environment aren't new projects, and are called what they are.</summary>
    private string Title => probe is { IsAlreadyAdded: true } ? Localizer[nameof(AppStrings.MonitoringReconnectProject), probe.WatchedProjectName ?? ""]
        : MonitoringId is not null ? Localizer[nameof(AppStrings.MonitoringReconnect)]
        : joining is not null ? Localizer[nameof(AppStrings.MonitoringAddAnEnvironmentTo), joining.Name ?? ""]
        : Localizer[nameof(AppStrings.MonitoringAddAProject)];

    private string? ResultTitle => probe?.Outcome switch
    {
        null => null,
        AddressProbeOutcome.Found => Localizer[nameof(AppStrings.MonitoringFoundApp), probe.AppTitle ?? Host(probe.Address)].Value,
        AddressProbeOutcome.NotFound => Localizer[nameof(AppStrings.MonitoringNoAppAnswered)].Value,
        _ => Localizer[nameof(AppStrings.MonitoringAddressDidNotAnswer), Host(probe.Address) is { Length: > 0 } host ? host : address ?? ""].Value
    };

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        address ??= Address;

        if (ProjectId is { } projectId && Connected is null && IsCallback is false)
        {
            joining = await projectsController.GetProject(projectId, null, CurrentCancellationToken);
        }
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (IsCallback is false)
        {
            // Reconnecting from Settings: the app's address is known, so it is looked for right away.
            if (Connected is null && string.IsNullOrWhiteSpace(Address) is false)
            {
                try
                {
                    await Find();
                }
                finally
                {
                    StateHasChanged(); // The button's turning too, when the address couldn't be asked about.
                }
            }

            return;
        }

        // Once, in the browser: the code can be exchanged only once, so a prerender must not spend it.
        await Finish(State, Code, Error, Iss);
    }

    private async Task Find()
    {
        if (isProbing || string.IsNullOrWhiteSpace(address))
            return;

        var asked = address;
        isProbing = true;
        ForgetResult();

        try
        {
            var found = await monitoringsController.ProbeAddress(new() { Address = asked, MonitoringId = MonitoringId }, CurrentCancellationToken);

            if (address != asked)
                return; // Another address was typed meanwhile.

            probe = found;
            name = found.WatchedProjectName ?? found.AppTitle ?? (Host(found.Address) is { Length: > 100 } host ? host[..100] : Host(found.Address));
            environment = EnvironmentOf(found);
        }
        catch (BadRequestException exp) when (address == asked)
        {
            ShowError(exp);
        }
        finally
        {
            isProbing = false;
        }
    }

    /// <summary>What the page shows is about the address in its field, so another address starts over.</summary>
    private void ForgetResult()
    {
        probe = null;
        connectError = null;
        CancelApproval();
    }

    private string EnvironmentOf(AddressProbeResultDto found)
    {
        // Approving an address already watched reconnects that environment and keeps its name, so the page shows it.
        if (found.IsAlreadyAdded)
            return found.WatchedEnvironment ?? "Production";

        return found.Environment is { } reported && IsFree(reported) ? reported : environmentChoices.FirstOrDefault(IsFree) ?? "";
    }

    /// <summary>Whether the project the environment joins, if any, has none of that name yet.</summary>
    private bool IsFree(string choice) => joining?.Monitorings.Any(taken => string.Equals(taken.Environment, choice, StringComparison.OrdinalIgnoreCase)) is not true;

    private async Task Connect()
    {
        if (isStarting || probe is null)
            return;

        isStarting = true;
        connectError = null;

        try
        {
            // The answer comes back as external sign-in's does (See MonitoringClientController.Callback).
            unsubscribe?.Invoke();
            unsubscribe = PubSubService.Subscribe(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, async payload => await InvokeAsync(() => Complete(payload?.ToString())));

            var port = localHttpServer.EnsureStarted();

            var start = await monitoringsController.StartConnect(new()
            {
                Address = probe.Address,
                Name = name,
                ProjectId = ProjectId,
                MonitoringId = MonitoringId,
                Environment = string.IsNullOrWhiteSpace(environment) ? null : environment.Trim(),
                LocalHttpPort = port is -1 ? null : port,
                LocalHttpNonce = localHttpServer.CreateExternalSignInNonce()
            }, CurrentCancellationToken);

            if (unsubscribe is null)
                return; // Cancelled, or another address was typed, meanwhile.

            isWaitingForApproval = true;

            // The customer's own app, where they sign in and approve.
            await externalNavigationService.NavigateTo(start.AuthorizeUrl!);
        }
        catch (Exception exp)
        {
            ShowError(exp);
        }
        finally
        {
            isStarting = false;
        }
    }

    /// <summary>The approval's answer, as the relative address of this page's callback with its query.</summary>
    private async Task Complete(string? url)
    {
        if (Uri.IsAppRelativeUrl(url) is false)
            return;

        var queryIndex = url!.IndexOf('?');
        if (queryIndex < 0 || url[..queryIndex].Equals(PageUrls.AddProjectCallback, StringComparison.OrdinalIgnoreCase) is false)
            return; // Another external sign-in's answer.

        unsubscribe?.Invoke();
        unsubscribe = null;

        var query = AppQueryStringCollection.Parse(url[queryIndex..]);
        string? Value(string key) => query.TryGetValue(key, out var value) && value?.ToString() is { Length: > 0 } text ? text : null;

        await Finish(Value("state"), Value("code"), Value("error"), Value("iss"));
    }

    private async Task Finish(string? state, string? code, string? error, string? iss)
    {
        try
        {
            var project = await monitoringsController.CompleteConnect(new() { State = state, Code = code, Error = error, Iss = iss, TimeZoneId = TimeZoneService.CurrentTimeZone.Id }, CurrentCancellationToken);
            isWaitingForApproval = false;
            ShowConnected(project);
        }
        catch (Exception exp)
        {
            ShowError(exp);
        }
    }

    /// <summary>On the page, where it stays beside what to change, rather than in a box that is gone once closed.</summary>
    private void ShowError(Exception exp)
    {
        if (exp is not KnownException)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }

        connectError = exp is KnownException ? exp.Message : Localizer[nameof(AppStrings.UnknownException)];
        CancelApproval();
        StateHasChanged();
    }

    /// <summary>The form again, as a new page: this one stays the same component, which looks for the address only as it opens.</summary>
    private void TryAgain()
        => NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameters(PageUrls.AddProject, new Dictionary<string, object?> { ["address"] = Address, ["project"] = ProjectId, ["monitoring"] = MonitoringId }), forceLoad: true);

    /// <summary>
    /// The last step, in place of the approval's answer in the address, which can't be spent twice. It gets the project a new
    /// environment was added to, so it can say when the app's report put it in another; a reconnect keeps its own project.
    /// </summary>
    private void ShowConnected(MonitoringDto project)
        => NavigationManager.NavigateTo($"{PageUrls.AddProject}?connected={project.Id}{(ProjectId is { } addedTo && probe is not { IsAlreadyAdded: true } ? $"&project={addedTo}" : "")}", replace: true);

    private async Task Cancel()
    {
        CancelApproval();
        await approveButton.FocusAsync(); // The button pressed goes, and the keyboard's place with it.
    }

    private void CancelApproval()
    {
        unsubscribe?.Invoke();
        unsubscribe = null;
        isWaitingForApproval = false;
    }

    private async Task Copy(string text)
    {
        await clipboard.WriteText(text);
        copied = text;
    }

    private static string Host(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Authority : url ?? "";

    /// <summary>A host name inside a translated sentence, kept left to right in Persian and Arabic (FSI ... PDI, as &lt;bdi&gt; does).</summary>
    private static string Isolate(string text) => $"⁨{text}⁩";

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        unsubscribe?.Invoke();

        await base.DisposeAsync(disposing);
    }
}
