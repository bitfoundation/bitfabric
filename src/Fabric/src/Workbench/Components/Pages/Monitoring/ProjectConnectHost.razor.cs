using Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring;

/// <summary>
/// Hosts the app's add page in the case the Case switch picks. The page reads its case from its address (the address to
/// look for, the project it joins, the approval's answer, the project just connected), so the host puts it there; a case
/// that starts with a press, such as waiting for the approval, gets that press too. Typing an address and going through
/// the approval works as well: the approval page is the sample world's, and answers as the case says, approved by default.
/// </summary>
public partial class ProjectConnectHost
{
    public const string CaseSwitch = WorkbenchApprovalNavigation.CaseSwitch;

    public const string FoundCase = "found";

    /// <summary>"Add an environment" on a project's page: the project the Project switch names, or Inkpad.</summary>
    public const string JoiningCase = "joining";

    /// <summary>A colleague added an environment of the same name while the form was open.</summary>
    public const string TakenCase = "taken";

    public const string DeclinedCallbackCase = "callback-declined";

    public const string ReconnectCase = "reconnect";

    /// <summary>Reconnecting an environment at the new address of its app.</summary>
    public const string MovedCase = "reconnect-moved";

    /// <summary>Reconnecting an environment at an address where another app is.</summary>
    public const string AnotherAppCase = "reconnect-another-app";

    public const string ConnectedCase = "connected";

    public const string AllInCase = "connected-all";

    public const string BlockedCase = "connected-blocked";

    public const string ProblemsCase = "connected-problems";

    /// <summary>Three minutes after it opens, the page stops looking and says which location it didn't hear from.</summary>
    public const string NoReportCase = "connected-no-report";

    [AutoInject] private WorkbenchPushNotificationService pushNotificationService = default!;
    [AutoInject] private NotificationPreferenceService notificationPreferenceService = default!;

    private string? Case => Scenario.GetSwitch(CaseSwitch);

    /// <summary>The project a connected case shows, just connected unless it shows problems; null in the other cases.</summary>
    private string? ConnectedProject => Case switch
    {
        ConnectedCase or AllInCase or BlockedCase => "parcelpoint",
        ProblemsCase => "brightcart",
        NoReportCase => "parcelpoint-test",
        _ => null
    };

    /// <summary>The project the form adds an environment to; null when it adds a project.</summary>
    private SampleProject? Joined => ConnectedProject is not null || Case is ReconnectCase or MovedCase or AnotherAppCase ? null
        : World.Find(Scenario.GetSwitch(ProjectOpsHost.ProjectSwitch) ?? (Case is JoiningCase or TakenCase or DeclinedCallbackCase ? "inkpad" : ""));

    protected override async Task OnBeforeAppPage()
    {
        switch (Case)
        {
            case AllInCase:
                World.Find(ConnectedProject!)!.ReadingsIn = null;
                break;
            case TakenCase:
                World.NameTakenMeanwhile = "Test";
                break;
            case BlockedCase:
                // This device turned notifications on before, and its browser blocks them now.
                pushNotificationService.IsBlocked = true;
                await notificationPreferenceService.SetEnabled(true);
                break;
        }
    }

    /// <summary>What the add page reads from its address for the case: the app's address, the project it joins, the approval's answer or the connected project.</summary>
    protected override IReadOnlyDictionary<string, object?> QueryOfSwitches()
    {
        string? address = null, state = null, code = null, error = null, connected = null, monitoring = null;

        switch (Case)
        {
            case FoundCase or WorkbenchApprovalNavigation.ApprovingCase or WorkbenchApprovalNavigation.DeclinedCase:
                address = "taskbloom.app";
                break;
            case JoiningCase or TakenCase:
                address = "test.inkpad.so";
                break;
            case "static":
                address = "shopwave.store";
                break;
            case "unknown-version":
                address = "menuly.app";
                break;
            case "not-bit":
                address = "myblog.com";
                break;
            case "unreachable":
                address = "staging.taskbloom.app";
                break;
            case ReconnectCase or MovedCase or AnotherAppCase:
                var project = World.Find(Scenario.GetSwitch(ProjectOpsHost.ProjectSwitch) ?? "crewboard") ?? World.Find("crewboard")!;
                address = Case switch
                {
                    MovedCase => $"my.{new Uri(project.Address).Authority}",
                    AnotherAppCase => "taskbloom.app",
                    _ => new Uri(project.Address).Authority
                };
                monitoring = project.Id.ToString();
                break;
            case "callback":
                (address, state, code) = ("taskbloom.app", MonitoringSampleWorld.SampleApprovalState, "workbench-sample-code");
                break;
            case DeclinedCallbackCase:
                (address, state, error) = ("test.inkpad.so", MonitoringSampleWorld.SampleApprovalState, "access_denied");
                break;
        }

        if (ConnectedProject is { } connectedProject)
        {
            connected = (World.Projects.FirstOrDefault(project => project.Id.ToString() == NavigationQuery("connected")) ?? World.Find(connectedProject))!.Id.ToString();
        }

        return new Dictionary<string, object?>
        {
            ["address"] = address,
            ["project"] = (Joined?.ProjectId ?? Joined?.Id)?.ToString(),
            ["monitoring"] = monitoring,
            ["state"] = state,
            ["code"] = code,
            ["error"] = error,
            ["connected"] = connected
        };
    }

    /// <summary>The page connected a project by itself: the view's case follows, so a reload shows the last step.</summary>
    protected override WorkbenchScenario SwitchesOfQuery(WorkbenchScenario scenario, IReadOnlyDictionary<string, string> query)
        => query.ContainsKey("connected") && ConnectedProject is null ? scenario.WithSwitch(CaseSwitch, ConnectedCase) : scenario;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (IsReady is false || isApprovalPressed || Case is not (WorkbenchApprovalNavigation.ApprovingCase or WorkbenchApprovalNavigation.DeclinedCase or TakenCase))
            return;

        // The case begins once the app was found and "Continue to approval" was pressed.
        isApprovalPressed = true;

        await Press(".add-page .inline-action");
    }

    private bool isApprovalPressed;

    private string? NavigationQuery(string key) => WorkbenchUrls.ReadQuery(NavigationManager.Uri, key);
}
