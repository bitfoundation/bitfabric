using System.Globalization;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// The sample world of one view: a copy of the sample projects that the monitoring pages
/// change as a team would, so "I'm on it", an update, saved settings, a maintenance window, picked locations or a
/// disconnection show at once. A reload starts again from the samples.
/// </summary>
/// <param name="create">Builds the projects from the current minute.</param>
public sealed class MonitoringSampleWorld(Func<DateTimeOffset, List<SampleProject>> create)
{
    /// <summary>The <c>state</c> of the approval the add page's "back from the approval" cases come back with.</summary>
    public const string SampleApprovalState = "workbench-sample-approval";

    private List<SampleProject>? projects;
    private readonly Dictionary<string, (AddressProbeResultDto Found, StartConnectRequestDto Request)> approvals = [];

    /// <summary>The projects, in the order the server lists them; created on first use.</summary>
    public List<SampleProject> Projects => projects ??= create(MonitoringSamples.Now());

    /// <summary>A team created on the projects page: it has no project yet.</summary>
    public bool IsNewTeam { get; set; }

    /// <summary>The environment's name a colleague gives to another app of the project while the add page is open.</summary>
    public string NameTakenMeanwhile { get; set; } = "";

    /// <summary>What the created team is called, which a license issued to it names.</summary>
    public string? NewTeamTitle { get; private set; }

    /// <summary>Raised when the projects page creates a team, so its host shows the new team.</summary>
    public event Action? TeamCreated;

    public DateTimeOffset Now => DateTimeOffset.UtcNow;

    public SampleProject Get(Guid id)
        => Projects.FirstOrDefault(project => project.Id == id) ?? throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException);

    public SampleProject? Find(string key) => Projects.FirstOrDefault(project => project.Key == key);

    /// <summary>The environments of a project, as the projects stand-in groups them.</summary>
    public IEnumerable<SampleProject> EnvironmentsOf(Guid projectId) => Projects.Where(project => (project.ProjectId ?? project.Id) == projectId);

    public SampleProject? FindBySlug(string? slug) => Projects.FirstOrDefault(project => string.Equals(project.StatusPage.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public SampleIncident GetIncident(Guid id, out SampleProject project)
    {
        foreach (var candidate in Projects)
        {
            if (candidate.Incidents.FirstOrDefault(incident => incident.Id == id) is { } incident)
            {
                project = candidate;
                return incident;
            }
        }

        throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException);
    }

    /// <returns>Whether a host shows the new team, in place of the page that created it.</returns>
    public bool CreateTeam(string? title)
    {
        IsNewTeam = true;
        NewTeamTitle = title;
        TeamCreated?.Invoke();

        return TeamCreated is not null;
    }

    /// <summary>
    /// What is at an address, for the environment that is reconnected there when one is: its app moved to any address that
    /// isn't another project's or one of the samples, which are other apps.
    /// </summary>
    public AddressProbeResultDto Probe(string? typed, Guid? monitoringId)
    {
        var found = MonitoringSamples.Probe(typed, Projects);

        if (monitoringId is not { } id)
            return found;

        var moving = Get(id);

        if (moving.Address == found.Address)
            return found;

        if (found.IsAlreadyAdded)
            throw new BadRequestException(string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringAddressAlreadyConnected, found.WatchedProjectName));

        if (found.Outcome is AddressProbeOutcome.Found)
        {
            if (MonitoringSamples.Addresses.Any(sample => $"https://{sample.Host}" == found.Address))
                throw new BadRequestException(string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringAnotherAppAtAddress, moving.Name));

            found.AppTitle = moving.Name;
        }

        found.IsAlreadyAdded = true;
        found.WatchedProjectName = moving.Name;
        found.WatchedEnvironment = moving.Environment;
        found.WatchedAddress = moving.Address;

        return found;
    }

    /// <summary>Starts an approval in the customer's app: the address of its sample approval page, with the state it comes back with.</summary>
    public string BeginApproval(AddressProbeResultDto found, StartConnectRequestDto request)
    {
        var state = Guid.NewGuid().ToString("N");
        approvals[state] = (found, request);

        return $"{found.ServerAddress ?? found.Address}/api/v1/OAuth/Authorize?response_type=code&client_id=bit-fabric&scope=monitoring&state={state}";
    }

    /// <summary>The state of one of this world's approvals in an approval page's address; null for any other address.</summary>
    public string? ApprovalStateOf(string url)
    {
        var state = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? System.Web.HttpUtility.ParseQueryString(uri.Query)["state"] : null;

        return state is not null && approvals.ContainsKey(state) ? state : null;
    }

    /// <summary>
    /// The approval came back with a code: the app it was asked of is added, as a project of its own or in the one it was
    /// asked for, or reconnected when it is watched already. The sample state of the add page's cases stands for Taskbloom.
    /// </summary>
    public SampleProject CompleteApproval(string? state)
    {
        if (state is null || (approvals.Remove(state, out var approval) is false && state != SampleApprovalState))
            throw new BadRequestException(AppStrings.MonitoringApprovalExpired);

        var found = approval.Found ?? MonitoringSamples.Probe("taskbloom.app", Projects);
        var now = MonitoringSamples.Now();

        if (Projects.FirstOrDefault(project => project.Address == (found.WatchedAddress ?? found.Address)) is { } existing)
        {
            existing.Address = found.Address!;
            existing.ServerAddress = found.ServerAddress == found.Address ? null : found.ServerAddress;
            existing.ConnectionStatus = ProjectConnectionStatus.Connected;
            existing.ConnectionProblem = null;
            existing.CheckedAt = now;
            existing.ApprovedOn = now;
            existing.Version++;
            return existing;
        }

        var joined = approval.Request?.ProjectId is { } projectId ? EnvironmentsOf(projectId).FirstOrDefault() : null;
        var added = MonitoringSamples.NewlyConnected(now, found, joined?.Name ?? approval.Request?.Name);
        added.ProjectId = approval.Request?.ProjectId;
        added.Environment = approval.Request?.Environment ?? found.Environment ?? added.Environment;
        Projects.Insert(0, added);
        IsNewTeam = false;

        return added;
    }

    /// <summary>
    /// The Scans tab looked again while scans waited or ran: from the second look on, the running one finishes and the next
    /// one starts, so "Run scans now" ends in results a few looks later.
    /// </summary>
    public void MoveScansOn(SampleProject project)
    {
        if (project.PendingScans.Count is 0)
            return;

        if (project.ScanLooks++ is 0)
            return;

        var now = DateTimeOffset.UtcNow;

        if (project.PendingScans.FirstOrDefault(scan => scan.StartedAt is not null) is { } running)
        {
            var version = running.Trigger is ProjectScanTrigger.Deployment ? project.ApplicationVersion : null;
            project.ScanRuns.Insert(0, MonitoringSamples.Scan(project, running.Kind, running.Trigger, now, ProjectScanOutcome.Completed, project.ScanProfile, 0, version, project.ScanRuns.Count));
            project.PendingScans.Remove(running);
        }

        if (project.PendingScans.FirstOrDefault(scan => scan.StartedAt is null) is { } queued)
        {
            queued.StartedAt = now;
        }

        if (project.PendingScans.Count is 0)
        {
            project.ScanLooks = 0;
        }
    }

    /// <summary>Reveals the next location's reading of a project whose first checks are running, one each time it is read.</summary>
    public void RevealNextReading(SampleProject project)
    {
        if (project.ReadingsIn is { } readingsIn && readingsIn < project.Readings.Count)
        {
            project.ReadingsIn = readingsIn + 1;
        }
    }

    /// <summary>The scans of a project, as its Scans tab shows them.</summary>
    public static ProjectScansDto ScansOf(SampleProject project) => new()
    {
        MonitoringId = project.Id,
        Address = project.Address,
        Latest = [.. ScanFindings.AvailableKinds.Select(kind => project.ScanRuns.FirstOrDefault(run => run.Kind == kind)).OfType<ProjectScanDto>()],
        Pending = [.. project.PendingScans],
        Settings = project.ScanSettings,
        CanRunAgainAt = project.CanRunScansAgainAt > DateTimeOffset.UtcNow ? project.CanRunScansAgainAt : null
    };
}
