using System.ComponentModel;
using System.Reflection;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Server.Api.Features.Monitoring;

/// <summary>
/// Project monitoring for AI apps (bitfabric-internal/specs/monitoring.md, AI apps): what the projects page and a
/// project's tabs show, and the few things those tabs let the team do, as tools. They are served on <c>/mcp</c>, which
/// grok.com or any other MCP client adds as a connector once the user approves it through the app's OAuth, and handed to
/// the in-app assistant as well (See <see cref="AIFunctions"/>).
/// <para>
/// Guarded as the api is: a signed-in user with a team selected (<see cref="AuthPolicies.TENANT_SELECTED"/>), and every
/// query through the tenant filter of the team the caller's token is for: the app's own token's, or the one an OAuth
/// approval was given in (See OAuthController.ResolveTenantId). They read and write through the services the pages'
/// controllers use (<see cref="MonitoringsService"/>, <see cref="ProjectIncidentsService"/>, <see cref="ProjectSlaReports"/>,
/// <see cref="StatusPageService"/>), so a tool can do nothing a page can't, and returns compact JSON: times in UTC ISO
/// 8601, the project's time zone where a page uses it, durations with their unit in the name, and a message for the model
/// rather than an error when a request can't be answered.
/// </para>
/// </summary>
[McpServerToolType]
public partial class ProjectMonitoringMcpTools(AppDbContext dbContext,
    MonitoringsService monitoringsService,
    Projects.ProjectsService projectsService,
    ProjectIncidentsService incidentsService,
    ProjectSlaReports slaReports,
    StatusPageService statusPages,
    StatusPageHostNames hostNames,
    ProjectTroubleshootPrompts troubleshootPrompts,
    ServerApiSettings settings,
    IAuthorizationService authorizationService,
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider) : IAsyncDisposable
{
    private const string ProjectParameter = "The project's environment: its id, or its name or address as the user says it, such as \"Todo\" for its Production, \"Todo (Test)\" or \"todo.bitplatform.dev\". A name or address is matched case-insensitively among the environments of the user's team's projects (See GetProjects).";

    private const string ConfirmFirst = "It changes the project for the whole team, so first tell the user exactly what you are about to do and call it only once they have confirmed in the conversation.";

    [McpServerTool(Name = nameof(GetProjects), Title = "List the projects and their environments", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists every project of the user's team in bit Fabric, those needing someone first. A project is one of their apps; it has a License (Licensed until a date, LicenseEndingSoon within a month, LicenseInGrace for two weeks after it ended while bit CLI keeps working, LicenseEnded, Trial until a date, TrialEnded, None, or Unknown while bit Fabric doesn't know the project's id yet) and one environment per deployment bit Fabric monitors, such as Production and Test. Each environment has its health right now: Operational; Degraded, some parts don't work while the app itself does; Down; NeedsReconnecting, bit Fabric's approval in the app stopped working, so nothing is read until a team member reconnects it on the environment's Settings tab; Disconnected, a team member disconnected it on its Settings tab, so nothing is read until someone reconnects it; NotCheckedYet, its first checks are running; or NoData. Each environment also has its uptime over the last 30 days, the days of those 30 a check found it down or a part failing, as its card's day bars show them, the typical (median) and the slowest 5% response time of its home page over the last 24 hours past any cache (the server's own time), the typical time a visitor waits for it through the cache in front of the app when one answers it, the parts not working right now by the app's own names, its ongoing incident, a cache warning, and when it was last checked. Call it first for any question about the user's projects or apps, such as \"are my projects healthy?\", \"how did they do this month?\" or \"which licenses end soon?\". The other tools take an environment by its name as listed here, such as \"Orbit\" for Production or \"Orbit (Test)\", or by its address.")]
    public async Task<JsonElement> GetProjects(
        [Description("The IANA time zone the last 30 days are counted in, such as \"Asia/Tehran\": the user's own when they say it. UTC when left out.")] string? timeZone = null,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var zone = MonitoringsController.ZoneOf(timeZone);
        var projects = await projectsService.GetProjects(zone, cancellationToken);

        return Result(new ProjectList(await TeamName(cancellationToken), zone.Id, [.. projects.Select(project => new ProjectSummary(
            project.Id,
            project.Name,
            LicenseOf(project.License),
            project.License.Until,
            [.. project.Monitorings.Select(environment => new EnvironmentSummary(
                environment.Id,
                environment.Environment,
                environment.Name,
                environment.Address,
                HealthOf(environment),
                environment.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded ? environment.ConnectionProblem : null,
                Round(environment.Uptime30Days, 3),
                environment.MedianMs,
                environment.P95Ms,
                environment.MedianVisitorMs,
                environment.FailingChecks,
                OngoingOf(environment),
                environment.HasCacheWarning ? CacheWarning : null,
                environment.LastCheckedAt,
                [.. environment.Last30Days.Where(day => day.Tone is ProjectDayTone.Down or ProjectDayTone.Degraded)
                                          .Select(day => new DayWithProblems(day.Date, $"{day.Tone}", day.DownMinutes, day.DegradedMinutes))]))]))]));
    }

    [McpServerTool(Name = nameof(GetLicenses), Title = "List the team's licenses", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists the licenses the user's team holds for its projects, newest first, each project's newest for each first commit: the project each is for, the first commit of the project's git history it names, its plan (free), when it was issued and until when it lasts, where it stands (InForce; EndingSoon, within a month, so renew it; InGrace, ended less than two weeks ago while bit CLI keeps working; Ended), and who got it. A license goes into the project's bit.json from bitfabric.co's license page, which bit CLI links to, or with bit license; this tool never gives the license itself.")]
    public async Task<JsonElement> GetLicenses(CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var now = timeProvider.GetUtcNow();

        var licenses = await dbContext.IssuedLicenses.AsNoTracking()
            .OrderByDescending(license => license.IssuedOn)
            .ThenByDescending(license => license.Id)
            .Select(license => new
            {
                license.ProjectId,
                ProjectName = license.Project!.Name,
                license.FirstCommit,
                license.Plan,
                license.IssuedOn,
                license.ExpiresOn,
                IssuedBy = license.IssuedBy == null ? null : license.IssuedBy.FullName ?? license.IssuedBy.Email ?? license.IssuedBy.PhoneNumber ?? license.IssuedBy.UserName
            })
            .ToListAsync(cancellationToken);

        return Result(new LicenseList(await TeamName(cancellationToken), [.. licenses.DistinctBy(license => (license.ProjectId, license.FirstCommit)).Select(license => new LicenseSummary(
            new(license.ProjectId, license.ProjectName),
            license.FirstCommit,
            license.Plan,
            license.IssuedOn,
            license.ExpiresOn,
            $"{Projects.ProjectLicenses.StateOf(license.ExpiresOn, now)}",
            license.IssuedBy))]));
    }

    /// <summary>A project's license as GetProjects names it.</summary>
    private static string LicenseOf(ProjectLicenseDto license) => (license.Kind, license.State) switch
    {
        (ProjectLicenseKind.Licensed, LicenseState.EndingSoon) => "LicenseEndingSoon",
        (ProjectLicenseKind.Licensed, LicenseState.InGrace) => "LicenseInGrace",
        _ => $"{license.Kind}"
    };

    [McpServerTool(Name = nameof(GetProject), Title = "Show a project in detail", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Shows one project in detail, as its Overview does: its health, every part of the app from its last health report grouped by category, each with its status (Healthy, Degraded, Unhealthy, or NotConfigured: its settings are missing, which is a setup finding rather than an outage), the app's own message about it, what it proves, how long it took against its limit in milliseconds, when a reused result was measured, and since when it has been in that status; the build it runs, its last deployment and restart, a maintenance window it is in right now, and where it is checked from with each location's newest reading.")]
    public async Task<JsonElement> GetProject([Description(ProjectParameter)] string project, CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var details = await monitoringsService.GetMonitoring(found.Id, cancellationToken);
        var dto = details.Monitoring!;
        var now = timeProvider.GetUtcNow();

        var maintenance = (await incidentsService.GetMaintenanceWindows(found.Id, cancellationToken))
            .FirstOrDefault(window => new ProjectMaintenanceWindow { StartsAt = window.StartsAt, EndsAt = window.EndsAt, RepeatsWeekly = window.RepeatsWeekly }.Covers(now));

        // The worst group first, and in each the worst part first, as the Overview puts what needs attention on top.
        PartGroup[] parts = [.. details.Checks
            .Select(check => (Category: string.IsNullOrWhiteSpace(check.Category) ? "Other" : check.Category.Trim(),
                              Part: new Part(check.Key,
                                             string.IsNullOrWhiteSpace(check.Title) ? check.Key ?? "" : check.Title,
                                             check.IsNotConfigured ? NotConfigured : $"{check.Status}",
                                             check.Description,
                                             check.About,
                                             check.DurationMs,
                                             check.TimeoutMs,
                                             check.VerifiedAt,
                                             check.Since)))
            .GroupBy(entry => entry.Category, entry => entry.Part)
            .OrderBy(group => group.Min(part => StatusRank(part.Status)))
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new PartGroup(group.Key, [.. group.OrderBy(part => StatusRank(part.Status)).ThenBy(part => part.Title, StringComparer.OrdinalIgnoreCase)]))];

        // bit Fabric's own server reads the report; the bitplatform Network's locations the customer picked time the home page.
        CheckedFrom[] checkedFrom =
        [
            new(settings.Monitoring.Region, null, "The health report with every part of the app, and the home page", details.CheckedAt, null, details.HomePageMs, details.HomePageVisitorMs, details.ReportMs, null),
            .. dto.Locations.Select(NetworkLocations.Find).OfType<NetworkLocation>().Select(location =>
                details.NetworkReadings.FirstOrDefault(reading => reading.Location == location.Code) is { } reading
                    ? new CheckedFrom(location.Name, location.Code, "The home page", reading.At, reading.Colo, reading.ResponseMs, null, null, reading.ResponseMs is not null)
                    : new CheckedFrom(location.Name, location.Code, "The home page", null, null, null, null, null, null))
        ];

        return Result(new ProjectDetail(dto.Id,
            dto.Name,
            dto.Address,
            dto.ServerAddress,
            HealthOf(dto),
            dto.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded ? dto.ConnectionProblem : null,
            found.TimeZoneId,
            OngoingOf(dto),
            maintenance?.Title,
            details.CheckedAt,
            details.ReportMs,
            details.ApplicationVersion,
            details.LastDeployedAt,
            details.LastRestartedAt,
            parts,
            checkedFrom));
    }

    [McpServerTool(Name = nameof(GetTroubleshootPrompt), Title = "Get the prompt to troubleshoot a project with the AI that works on its code", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Returns the prompt a project's Troubleshoot button shows, in English, as Markdown, for the AI that works on the app's code (Claude Code, Codex, Copilot or another) in its repository: when the environment needs reconnecting, why bit Fabric can't read its health report, the addresses of the OAuth flow it uses, and what to check for that problem; otherwise how the app is doing, the parts that fail and since when, the build that runs and how to investigate with the project's own troubleshoot skill and dev MCP. Call it when the user asks how to fix a project, why it needs reconnecting, or what to tell their coding AI; give them the prompt as it is, or follow it yourself when you work in that repository.")]
    public async Task<JsonElement> GetTroubleshootPrompt([Description(ProjectParameter)] string project, CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var prompt = await troubleshootPrompts.For(found.Id, cancellationToken);

        return Result(new TroubleshootPrompt(new ProjectRef(found.Id, found.Name), $"{prompt.Kind}", prompt.Prompt));
    }

    [McpServerTool(Name = nameof(GetChecksMap), Title = "Show a project's checks map", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Shows the parts of an app its health checks cover, as its Checks map tab draws it: every part its last health report names (its database, cache, file storage, email, SMS, push, AI services, sign-in providers and the like, by the app's own names), grouped by category, each with what lies behind it when the app's report names it (the outside service, such as Twilio behind SMS, its host and an AI part's model), its status (Healthy, Degraded, Unhealthy, or NotConfigured: its settings are missing, a setup finding rather than an outage), since when, when the app last really ran it, how long that took, its typical (average) and slowest time over the last 24 hours in milliseconds, how many of the last 24 hours' rounds found it failing or degraded, and the ongoing incident about it. Call it for questions such as \"what does my app check?\" or \"which of my app's services is slow?\".")]
    public async Task<JsonElement> GetChecksMap([Description(ProjectParameter)] string project, CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var map = await monitoringsService.GetMap(found.Id, cancellationToken);

        // The worst group first, and in each the worst part first, as GetProject ranks them.
        MapGroup[] groups = [.. map.Parts
            .Select(part => (Category: string.IsNullOrWhiteSpace(part.Category) ? "Other" : part.Category.Trim(),
                             Part: new MapPart(part.Key,
                                               part.Title ?? part.Key ?? "",
                                               part.IsNotConfigured ? NotConfigured : $"{part.Status}",
                                               part.Provider,
                                               part.Model,
                                               part.Host,
                                               part.Since,
                                               part.CheckedAt,
                                               part.LastMs,
                                               part.TypicalMs,
                                               part.SlowestMs,
                                               part.Rounds,
                                               part.ProblemRounds,
                                               part.OngoingIncidentId)))
            .GroupBy(entry => entry.Category, entry => entry.Part)
            .OrderBy(group => group.Min(part => StatusRank(part.Status)))
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new MapGroup(group.Key, [.. group.OrderBy(part => StatusRank(part.Status)).ThenBy(part => part.Title, StringComparer.OrdinalIgnoreCase)]))];

        return Result(new ChecksMap(new ProjectRef(found.Id, found.Name), map.CheckedAt, map.HomePageMs, groups));
    }

    [McpServerTool(Name = nameof(GetIncidents), Title = "List incidents", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists incidents, ongoing ones first, then the newest: what broke, its impact (Down, or Degraded when some parts failed while the app worked), when it began and ended and how long it took, the parts it was about by the app's own names, whether a deployment shortly before it is its likely cause, whether it happened during maintenance, who acknowledged it, the story of its updates, who was alerted and whether each alert arrived, and once it is over a prompt for the team's AI agent to find the cause in the app's logs. Incidents bit Fabric opened from the checks close by themselves once the checks pass again.")]
    public async Task<JsonElement> GetIncidents(
        [Description(ProjectParameter + " Leave it out for every project of the team.")] string? project = null,
        [Description("How many days back ended incidents go, 1 to 90; ongoing ones always come. 30 when left out.")] int days = 30,
        [Description("True for only the incidents still going on.")] bool ongoingOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var since = timeProvider.GetUtcNow().AddDays(-Math.Clamp(days, 1, 90));

        List<ProjectMonitoring> projects;

        if (string.IsNullOrWhiteSpace(project))
        {
            projects = await dbContext.Monitorings.AsNoTracking()
                .Where(candidate => dbContext.ProjectIncidents.Any(incident => incident.MonitoringId == candidate.Id && (incident.EndedAt == null || incident.StartedAt >= since)))
                .ToListAsync(cancellationToken);
        }
        else
        {
            var (found, problem) = await FindProject(project, cancellationToken);
            if (found is null)
                return Result(problem!);

            projects = [found];
        }

        List<Incident> incidents = [];

        foreach (var each in projects)
        {
            incidents.AddRange((await incidentsService.IncidentsOf(each, since, cancellationToken))
                .Where(incident => ongoingOnly is false || incident.EndedAt is null)
                .Select(incident => IncidentOf(incident, new(each.Id, each.Name))));
        }

        return Result(new IncidentList([.. incidents.OrderByDescending(incident => incident.Ongoing).ThenByDescending(incident => incident.StartedAt)]));
    }

    [McpServerTool(Name = nameof(GetHistory), Title = "Show a project's history", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Shows how a project did day by day, as its History tab does: for each day the app's uptime and its minutes down and degraded, from its incidents, and whether maintenance was planned that day; each part of the app with its uptime over the span and the days it had trouble; the incidents, deployments, restarts and maintenance windows of the span. Days run midnight to midnight in the time zone given, the project's own when none is.")]
    public async Task<JsonElement> GetHistory(
        [Description(ProjectParameter)] string project,
        [Description("How many days back from today, 1 to 90. 7 when left out.")] int days = 7,
        [Description("The IANA time zone the days are counted in, such as \"Europe/Berlin\"; the user's own when you know it. The project's time zone when left out.")] string? timeZone = null,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var zoneId = string.IsNullOrWhiteSpace(timeZone) ? found.TimeZoneId ?? "UTC" : timeZone.Trim();
        if (TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var zone) is false)
            return Result(new Problem($"\"{zoneId}\" is no time zone bit Fabric knows. Use an IANA time zone such as \"Europe/Berlin\", or leave it out for the project's own."));

        var now = timeProvider.GetUtcNow();
        var span = ProjectHistoryDays.Last(Math.Clamp(days, 1, 90), zone, now);

        var history = await incidentsService.GetHistory(new() { MonitoringId = found.Id, From = span[0].Start, To = now }, cancellationToken);

        // The rows History draws, as the server lists and names them: a part counts only while the app reports it.
        var partsOfTheApp = history.Parts.OrderBy(part => part.Title, StringComparer.OrdinalIgnoreCase);

        var appDays = ProjectHistoryDays.OfApp(history, span, now);

        return Result(new History(new(found.Id, found.Name),
            zone.Id,
            span[0].Start,
            now,
            history.WatchedSince,
            Round(ProjectHistoryDays.UptimeOf(appDays), 3),
            [.. appDays.Select(day => new HistoryDay(day.Date, $"{day.Tone}", Round(day.Uptime, 3), day.DownMinutes, day.DegradedMinutes, day.Maintenance))],
            [.. partsOfTheApp.Select(part =>
            {
                var partDays = ProjectHistoryDays.OfPart(history, part, span, now);
                return new HistoryPart(part.Key!, part.Title ?? part.Key!, Round(ProjectHistoryDays.UptimeOf(partDays), 3),
                    [.. partDays.Where(day => day.Tone is ProjectDayTone.Down or ProjectDayTone.Degraded)
                                .Select(day => new HistoryDay(day.Date, $"{day.Tone}", Round(day.Uptime, 3), day.DownMinutes, day.DegradedMinutes, day.Maintenance))],
                    part.ReportedFrom, part.ReportedTo);
            })],
            [.. history.Incidents.Select(incident => new HistoryIncident(incident.Id, incident.Title, $"{incident.Impact}", incident.StartedAt, incident.EndedAt,
                MinutesOf(incident.StartedAt, incident.EndedAt ?? now), incident.CheckTitles, incident.AfterDeployAt, incident.DuringMaintenance))],
            [.. history.Starts.Select(start => new Start(start.At, start.IsDeploy ? "Deployment" : "Restart", start.ApplicationVersion))],
            [.. history.Maintenance.Select(window => new Maintenance(window.Id, window.Title, window.StartsAt, window.EndsAt, window.RepeatsWeekly))]));
    }

    [McpServerTool(Name = nameof(GetDeployments), Title = "List a project's deployments and what each changed", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists the deployments of a project's environment that bit Fabric saw, newest first, as its Deployments tab does: when each went out, the app's version with its commit, the bit platform template version and whether it upgraded the template, and every setting of the app it changed, with its value before and after it. The settings are what the app reports to bit Fabric right after each deployment: how it renders (its Blazor mode and pre-rendering), caching (output caching, a CDN's edge cache, purging Cloudflare's), security (the HSTS and Content-Security-Policy headers, rate limits, two factor for everyone, passkeys, open sign-up), its languages, its store ids and the minimum app versions it requires, telemetry, the .NET version and the options the project was created with; never a secret. A deployment bit Fabric saw before it read settings, or whose settings it couldn't read, has none. It also gives the settings as the app reported them last, and when it was last asked for them (settingsReadAt): one that couldn't give them then still shows the ones before. Call it for questions such as \"what did my last deployment change?\", \"when did we upgrade the template?\" or \"is output caching on?\".")]
    public async Task<JsonElement> GetDeployments(
        [Description(ProjectParameter)] string project,
        [Description("How many of the newest deployments, 1 to 50. 10 when left out.")] int count = 10,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var page = await monitoringsService.GetDeployments(found.Id, 0, Math.Clamp(count, 1, 50), cancellationToken);

        return Result(new DeploymentList(new(found.Id, found.Name),
            found.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded or ProjectConnectionStatus.Disconnected ? NotSeeingDeployments : null,
            found.SettingsReadAt,
            JsonOf(found.Settings),
            [.. page.Deployments.Select(deployment => new Deployment(deployment.At,
                deployment.ApplicationVersion,
                deployment.TemplateVersion,
                deployment.PreviousTemplateVersion is { } previous && deployment.TemplateVersion is { } current && previous != current ? previous : null,
                deployment.Settings.Length > 0,
                deployment.Settings.Length > 0 && deployment.HasSettingsBefore
                    ? [.. deployment.Changes.Select(change => new SettingChange(change.Path, JsonOf(change.Before), JsonOf(change.After)))]
                    : null))],
            page.HasOlder));
    }

    private const string NotSeeingDeployments = "bit Fabric can't read the app right now, so it sees no new deployment until a team member reconnects it on the environment's Settings tab.";

    /// <summary>A value the app sent as JSON, written into the answer as the value it is rather than as a string; null for none.</summary>
    private static JsonElement? JsonOf(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [McpServerTool(Name = nameof(GetSlaReport), Title = "Show a project's SLA report", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Shows a month's SLA report, as the SLA tab does: the app's availability against the target the owner set, the downtime the target allows that month and how much of it is still affordable, how partial outages are weighed, the credit tier of the owner's contract the month falls into, each part of the app with its own availability, what was left out of the count (maintenance, time bit Fabric couldn't read the app, time before it watched it) and the last 12 months' figures. A month runs from midnight of its first day in the project's time zone; this month, so far, when none is given.")]
    public async Task<JsonElement> GetSlaReport(
        [Description(ProjectParameter)] string project,
        [Description("The year of the month, with month; leave both out for this month.")] int? year = null,
        [Description("The month, 1 to 12, with year; leave both out for this month.")] int? month = null,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        ProjectSlaReportDto report;

        try
        {
            report = await slaReports.Build(found, year, month, cancellationToken);
        }
        catch (BadRequestException)
        {
            return Result(new Problem($"Give both a year and a month among the last {ProjectSlaReports.MonthCount} months, this one included, or neither for this month."));
        }

        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(report.TimeZoneId ?? "UTC", out var projectZone) ? projectZone : TimeZoneInfo.Utc;

        return Result(new SlaReport(new(found.Id, found.Name),
            report.TimeZoneId,
            report.Year,
            report.Month,
            report.From,
            report.To,
            TimeZoneInfo.ConvertTime(report.From, zone),
            TimeZoneInfo.ConvertTime(report.To, zone),
            report.IsCurrent,
            report.Settings.TargetPercent,
            Round(report.App.Availability, 3),
            report.App.Availability is { } availability ? availability >= report.Settings.TargetPercent : null,
            Round(report.BudgetMinutes, 1),
            Round(report.LeftMinutes, 1),
            Round(report.App.WeightedMinutes, 1),
            Round(report.App.DownMinutes, 1),
            Round(report.App.PartialMinutes, 1),
            Round(report.App.CountedMinutes, 1),
            report.Settings.PartialWeight,
            report.Settings.DegradedWeight,
            report.Credit is { } credit ? new(credit.BelowPercent, credit.CreditPercent) : null,
            [.. report.Settings.Credits.Select(tier => new SlaCredit(tier.BelowPercent, tier.CreditPercent))],
            [.. report.Parts.Select(part => new SlaPart(part.Key, part.Title, Round(part.Availability, 3), Round(part.DownMinutes, 1), Round(part.PartialMinutes, 1), Round(part.CountedMinutes, 1)))],
            Round(report.MaintenanceMinutes, 1),
            Round(report.NoDataMinutes, 1),
            Round(report.NotWatchedMinutes, 1),
            [.. report.Maintenance.Select(window => new SlaMaintenance(window.Title, window.StartsAt, window.EndsAt, window.RepeatsWeekly, Round(window.Minutes, 1)))],
            [.. report.Months.Select(each => new SlaMonth(each.Year, each.Month, Round(each.Availability, 3), each.IsCurrent))]));
    }

    [McpServerTool(Name = nameof(GetStatusPage), Title = "Show a project's status page", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Shows a project's public status page, as its Status page tab does: whether it is published and its address, the team's own host name for it and whether it is active yet, its languages, the overall state and each component (a part of the app as its users know it) with its state, the incidents it shows right now, whether maintenance is going on, and how many visitors follow it by push.")]
    public async Task<JsonElement> GetStatusPage([Description(ProjectParameter)] string project, CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        if (await statusPages.Find(found.Id, cancellationToken) is not { } page)
            return Result(new Problem($"{found.Name} has no status page yet: one is made, unpublished, the first time a team member opens the project's Status page tab."));

        var status = await statusPages.BuildPublic(page, found, CultureInfo.CurrentUICulture.Name, cancellationToken);

        return Result(new StatusPageReport(new(found.Id, found.Name),
            page.IsPublished,
            statusPages.PublicUrlOf(page),
            page.CustomHostname,
            StatusPageHostNames.StateOf(page),
            HostNameRecords(page),
            page.Languages,
            $"{status.State}",
            status.InMaintenance,
            [.. status.Components.Select(component => new PageComponent(component.Name, $"{component.State}"))],
            [.. status.Active.Select(incident => new PageIncident(incident.Id, incident.Title, $"{incident.Impact}", incident.StartedAt))],
            await statusPages.FollowerCountOf(page.Id, cancellationToken),
            status.CheckedAt));
    }

    [McpServerTool(Name = nameof(ConnectStatusPageHostName), Title = "Put a project's status page on the team's own host name", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description("Puts a project's status page on a host name of the team's own, such as status.theirapp.com, as the Status page tab's \"On your own address\" does. It answers with two DNS records the user adds at their DNS provider: a TXT record that proves the host name is theirs, and a CNAME that points it at bit Fabric. Then call CheckStatusPageHostName. Connecting another host name replaces the one the page had. " + ConfirmFirst)]
    public async Task<JsonElement> ConnectStatusPageHostName(
        [Description(ProjectParameter)] string project,
        [Description("The host name, such as status.theirapp.com: a subdomain of a domain the user owns, with no https:// or path.")] string hostName,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var page = await statusPages.Ensure(found, cancellationToken);

        try
        {
            await hostNames.Connect(page, hostName, cancellationToken);
        }
        catch (BadRequestException exception)
        {
            return Result(new Problem(exception.Message));
        }

        return Result(new HostNameStep($"Claimed {page.CustomHostname}. Ask the user to add both records at their DNS provider, then call CheckStatusPageHostName.",
            page.CustomHostname, StatusPageHostNames.StateOf(page), HostNameRecords(page)));
    }

    [McpServerTool(Name = nameof(CheckStatusPageHostName), Title = "Check the DNS records of a project's status page host name", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Checks the DNS records the user added for their status page's own host name (See ConnectStatusPageHostName): once the TXT record holds the value bit Fabric gave, the host name is the team's and Cloudflare is asked to serve it; after that, it reads whether Cloudflare found the CNAME and issued the certificate, which can take a few minutes. The page answers on the host name once its state is active.")]
    public async Task<JsonElement> CheckStatusPageHostName([Description(ProjectParameter)] string project, CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var page = await statusPages.Ensure(found, cancellationToken);

        if (page.CustomHostname is null)
            return Result(new Problem($"{found.Name}'s status page has no host name of the team's own: connect one first with ConnectStatusPageHostName."));

        try
        {
            await hostNames.Check(page, cancellationToken);
        }
        catch (BadRequestException exception)
        {
            return Result(new Problem(exception.Message));
        }

        return Result(new HostNameStep(StatusPageHostNames.StateOf(page) is "active"
                ? $"https://{page.CustomHostname} serves the status page."
                : "The host name is the team's; Cloudflare now waits for the CNAME and issues the certificate. Check again in a few minutes.",
            page.CustomHostname, StatusPageHostNames.StateOf(page), HostNameRecords(page)));
    }

    /// <summary>The DNS records the team adds for its own host name: the TXT record until it is found, and the CNAME.</summary>
    private HostNameRecord[]? HostNameRecords(StatusPage page)
    {
        if (page.CustomHostname is not { } hostname)
            return null;

        return
        [
            .. page.CustomHostnameVerifiedOn is null ? [new HostNameRecord("TXT", StatusPageSettingsDto.VerificationRecordOf(hostname), page.CustomHostnameToken!)] : Array.Empty<HostNameRecord>(),
            .. settings.Monitoring.StatusPageCnameTarget is { } target ? [new HostNameRecord("CNAME", hostname, target)] : Array.Empty<HostNameRecord>()
        ];
    }

    [McpServerTool(Name = nameof(AcknowledgeIncident), Title = "Acknowledge an incident (I'm on it)", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Says \"I'm on it\" for an ongoing incident in the signed-in user's name, as the button on a project's Incidents tab does: the escalation stops, so nobody else is alerted about it, and an update tells the team who has it. " + ConfirmFirst + " An incident that is over, or that someone already acknowledged, stays as it is.")]
    public async Task<JsonElement> AcknowledgeIncident(
        [Description("The incident's id, from GetProjects or GetIncidents.")] Guid incidentId,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        var before = await dbContext.ProjectIncidents.AsNoTracking()
            .Where(incident => incident.Id == incidentId)
            .Select(incident => new { incident.MonitoringId, ProjectName = incident.Monitoring!.Name, incident.EndedAt, incident.AcknowledgedBy, incident.AcknowledgedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (before is null)
            return Result(new Problem("No incident of the user's team has that id: GetIncidents lists them."));

        var incident = await incidentsService.Acknowledge(incidentId, User.GetUserId(), await AuthorName(cancellationToken), cancellationToken);

        var message = before.EndedAt is not null ? "Nothing changed: the incident is already over."
            : before.AcknowledgedAt is not null ? $"Nothing changed: {before.AcknowledgedBy} acknowledged it already."
            : "Acknowledged: the escalation stopped, and the incident's updates say who is on it.";

        return Result(new Done(message, Incident: IncidentOf(incident, new(before.MonitoringId, before.ProjectName))));
    }

    [McpServerTool(Name = nameof(PostIncidentUpdate), Title = "Post a team update to an incident", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Adds the team's own update to an incident in the signed-in user's name, as a project's Incidents tab does, such as what they found or what they did. " + ConfirmFirst + " Show them the text you will post. An incident bit Fabric opened from the checks can't be marked Resolved: it closes by itself once the checks pass again.")]
    public async Task<JsonElement> PostIncidentUpdate(
        [Description("The incident's id, from GetProjects or GetIncidents.")] Guid incidentId,
        [Description("Where the team is: Investigating, Identified, Monitoring (a fix is in and they watch it) or Resolved.")] ProjectIncidentPhase phase,
        [Description("The update, in the user's words and language, at most 2000 characters.")] string text,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        if (string.IsNullOrWhiteSpace(text) || text.Trim().Length > 2000)
            return Result(new Problem("The update needs a text of at most 2000 characters."));

        var before = await dbContext.ProjectIncidents.AsNoTracking()
            .Where(incident => incident.Id == incidentId)
            .Select(incident => new { incident.MonitoringId, ProjectName = incident.Monitoring!.Name, incident.IsAutomatic, incident.Version })
            .FirstOrDefaultAsync(cancellationToken);

        if (before is null)
            return Result(new Problem("No incident of the user's team has that id: GetIncidents lists them."));

        if (before.IsAutomatic && phase is ProjectIncidentPhase.Resolved)
            return Result(new Problem("bit Fabric opened this incident from the checks, so it closes it by itself once they pass again: post Monitoring instead."));

        try
        {
            var incident = await incidentsService.PostUpdate(new() { IncidentId = incidentId, Phase = phase, Text = text.Trim(), Version = before.Version },
                                                             await AuthorName(cancellationToken), cancellationToken);

            return Result(new Done("Posted.", Incident: IncidentOf(incident, new(before.MonitoringId, before.ProjectName))));
        }
        catch (ConflictException)
        {
            return Result(new Problem("The incident changed while the update was being written, so nothing was posted: call again."));
        }
    }

    [McpServerTool(Name = nameof(ScheduleMaintenance), Title = "Schedule a maintenance window", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Schedules a maintenance window for a project, as its Settings tab does: bit Fabric goes on checking the app, but an incident that begins in the window alerts nobody, and the window doesn't count against the SLA. A weekly one comes again at the same time every week. " + ConfirmFirst + " Confirm the start and end with their time zone too.")]
    public async Task<JsonElement> ScheduleMaintenance(
        [Description(ProjectParameter)] string project,
        [Description("What the work is, such as \"Moving the database\", at most 200 characters.")] string title,
        [Description("When it starts, in ISO 8601 with its offset, such as 2026-11-14T02:00:00+01:00.")] DateTimeOffset startsAt,
        [Description("When it ends, in ISO 8601 with its offset; after the start, and less than a week after it for a weekly one.")] DateTimeOffset endsAt,
        [Description("True when it comes again every week at the same time.")] bool repeatsWeekly = false,
        CancellationToken cancellationToken = default)
    {
        if (await Refusal() is { } refusal)
            return Result(refusal);

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
            return Result(new Problem("The window needs a title of at most 200 characters."));

        if (endsAt <= startsAt || (repeatsWeekly && endsAt - startsAt >= TimeSpan.FromDays(7)))
            return Result(new Problem("The window has to end after it starts, and a weekly one less than a week after it."));

        var (found, problem) = await FindProject(project, cancellationToken);
        if (found is null)
            return Result(problem!);

        var window = await incidentsService.AddMaintenanceWindow(new() { MonitoringId = found.Id, Title = title.Trim(), StartsAt = startsAt, EndsAt = endsAt, RepeatsWeekly = repeatsWeekly }, cancellationToken);

        return Result(new Done("Scheduled: nobody is alerted about an incident that begins in it, and it doesn't count against the SLA.",
            Maintenance: new(window.Id, window.Title, window.StartsAt.ToUniversalTime(), window.EndsAt.ToUniversalTime(), window.RepeatsWeekly)));
    }

    /// <summary>
    /// The tools for the in-app assistant, each run in a scope of its own, as the assistant's other tools are: the
    /// conversation outlives any one turn, and a DbContext must not be shared by two of its turns.
    /// </summary>
    /// <param name="askForElevatedAccess">Has the user confirm it's them, on the request the tools run on (See <see cref="ElevatedAccessRefusal"/>).</param>
    public static IEnumerable<AIFunction> AIFunctions(IServiceProvider services, Func<CancellationToken, Task> askForElevatedAccess)
    {
        return typeof(ProjectMonitoringMcpTools).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(method => (Method: method, Tool: method.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(tool => tool.Tool is not null)
            .Select(tool => AIFunctionFactory.Create(tool.Method, _ => InScopeOfItsOwn(services, askForElevatedAccess), new AIFunctionFactoryOptions { Name = tool.Tool!.Name ?? tool.Method.Name }));
    }

    private AsyncServiceScope? ownScope;

    /// <summary>Null on <c>/mcp</c>, whose client has no window of the app to ask in.</summary>
    private Func<CancellationToken, Task>? askForElevatedAccess;

    private static ProjectMonitoringMcpTools InScopeOfItsOwn(IServiceProvider services, Func<CancellationToken, Task> askForElevatedAccess)
    {
        var scope = services.CreateAsyncScope();
        var tools = ActivatorUtilities.CreateInstance<ProjectMonitoringMcpTools>(scope.ServiceProvider);
        tools.ownScope = scope;
        tools.askForElevatedAccess = askForElevatedAccess;
        return tools;
    }

    public async ValueTask DisposeAsync()
    {
        if (ownScope is { } scope)
        {
            await scope.DisposeAsync();
        }
    }

    private ClaimsPrincipal User => httpContextAccessor.HttpContext?.User ?? new(new ClaimsIdentity());

    /// <summary>What the api asks of every monitoring request, in words for the model instead of a 401 or a 403.</summary>
    private async Task<Problem?> Refusal()
    {
        if (User.IsAuthenticated() is false)
            return new("The user isn't signed in to bit Fabric, and their projects need them to be.");

        if ((await authorizationService.AuthorizeAsync(User, AuthPolicies.TENANT_SELECTED)).Succeeded is false)
            return new("This bit Fabric session has no team, and projects belong to a team. The user makes one, or picks one, on bit Fabric's projects page; an AI app connected to bit Fabric then has to be connected again for that team.");

        return null;
    }

    /// <summary>
    /// What a page behind <see cref="AuthPolicies.ELEVATED_ACCESS"/> asks, for a tool that reads what it shows: the in-app
    /// assistant asks in the app's window and goes on once the user confirmed.
    /// </summary>
    private async Task<Problem?> ElevatedAccessRefusal(CancellationToken cancellationToken)
    {
        if (await IsConfirmed())
            return null;

        if (askForElevatedAccess is null)
            return new("This session's user hasn't confirmed lately that it's them, which this needs: they do so on the app's own page for it.");

        await askForElevatedAccess(cancellationToken);

        return await IsConfirmed() ? null : new("The app asked the user to confirm it's them, and they didn't, so nothing was read. Say so, and don't try again on your own.");

        async Task<bool> IsConfirmed() => (await authorizationService.AuthorizeAsync(User, AuthPolicies.ELEVATED_ACCESS)).Succeeded;
    }

    /// <summary>The team the request's token is for, so a user in several sees which one answers.</summary>
    private async Task<string?> TeamName(CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        var team = await dbContext.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == tenantId)
            .Select(tenant => new { tenant.Title, tenant.Name })
            .FirstOrDefaultAsync(cancellationToken);

        return team is null ? null : string.IsNullOrWhiteSpace(team.Title) ? team.Name : team.Title;
    }

    /// <summary>
    /// The one project of the team <paramref name="wanted"/> names: by id, then by its exact name or host, then by a part of
    /// either; or why there isn't exactly one, with the projects to choose from. A team has 100 projects at most.
    /// </summary>
    private async Task<(ProjectMonitoring? Project, Problem? Problem)> FindProject(string? wanted, CancellationToken cancellationToken)
    {
        var projects = await dbContext.Monitorings.AsNoTracking().OrderBy(project => project.Name).ToListAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(wanted))
            return (null, new("Say which project: its id, name or address.", ChoicesOf(projects)));

        var text = wanted.Trim();

        if (Guid.TryParse(text, out var id))
        {
            return projects.FirstOrDefault(project => project.Id == id) is { } byId
                ? (byId, null)
                : (null, new($"No project of the user's team has the id {id}.", ChoicesOf(projects)));
        }

        var host = HostOf(text);

        ProjectMonitoring[] matches = [.. projects.Where(project => string.Equals(project.Name?.Trim(), text, StringComparison.OrdinalIgnoreCase)
                                                          || (host is not null && (host == HostOf(project.Address) || host == HostOf(project.ServerAddress))))];

        if (matches.Length is 0)
        {
            matches = [.. projects.Where(project => project.Name?.Contains(text, StringComparison.OrdinalIgnoreCase) is true
                                                    || HostOf(project.Address)?.Contains(text, StringComparison.OrdinalIgnoreCase) is true)];
        }

        return matches.Length switch
        {
            1 => (matches[0], null),
            0 => (null, new($"No project of the user's team matches \"{text}\".", ChoicesOf(projects))),
            _ => (null, new($"{matches.Length} projects of the user's team match \"{text}\": ask the user which one they mean, then call again with its id.", ChoicesOf(matches)))
        };
    }

    private static ProjectChoice[] ChoicesOf(IEnumerable<ProjectMonitoring> projects)
        => [.. projects.Select(project => new ProjectChoice(project.Id, project.Name, project.Address))];

    /// <summary>"Todo.bitplatform.dev", "https://todo.bitplatform.dev/" and "www.todo.bitplatform.dev" alike as "todo.bitplatform.dev"; null for what is no address.</summary>
    private static string? HostOf(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var text = address.Trim();

        if (Uri.TryCreate(text.Contains("://", StringComparison.Ordinal) ? text : $"https://{text}", UriKind.Absolute, out var uri) is false || uri.Host.Length is 0)
            return null;

        var authority = uri.Authority.ToLowerInvariant();

        return authority.StartsWith("www.", StringComparison.Ordinal) ? authority[4..] : authority;
    }

    /// <summary>Who acts, as the page's own updates name them (See ClaimsPrincipalExtensions.GetDisplayName): a token issued to an AI app carries no name, so it is read from the account.</summary>
    private async Task<string> AuthorName(CancellationToken cancellationToken)
    {
        var name = User.GetEmail() ?? (User.FindFirst(ClaimTypes.Name) ?? User.FindFirst("unique_name"))?.Value;

        if (string.IsNullOrEmpty(name) is false)
            return name;

        var userId = User.GetUserId();

        return await dbContext.Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Email ?? user.UserName)
            .FirstOrDefaultAsync(cancellationToken) ?? $"{userId}";
    }

    /// <summary>As the project's card words it (See ProjectCard.StateText).</summary>
    private static string HealthOf(MonitoringDto project) => (project.ConnectionStatus, project.Health) switch
    {
        (ProjectConnectionStatus.ReconnectNeeded, _) => "NeedsReconnecting",
        (ProjectConnectionStatus.Disconnected, _) => "Disconnected",
        (ProjectConnectionStatus.FirstChecks, ProjectHealth.NoData) => "NotCheckedYet",
        (_, ProjectHealth.Down) => "Down",
        (_, ProjectHealth.Degraded) => "Degraded",
        (_, ProjectHealth.Operational) => "Operational",
        _ => "NoData"
    };

    private static OngoingIncident? OngoingOf(MonitoringDto project)
        => project.OngoingIncidentId is { } id ? new(id, project.OngoingIncident, project.OngoingIncidentSince!.Value) : null;

    /// <summary>A part whose settings are missing: a setup finding, not an outage.</summary>
    private const string NotConfigured = "NotConfigured";

    /// <summary>Failing first, then degraded, then not configured, as the Overview ranks its parts.</summary>
    private static int StatusRank(string status) => status switch
    {
        nameof(HealthCheckStatus.Unhealthy) => 0,
        nameof(HealthCheckStatus.Degraded) => 1,
        NotConfigured => 2,
        _ => 3
    };

    private Incident IncidentOf(ProjectIncidentDto incident, ProjectRef project) => new(incident.Id,
        project,
        $"{incident.Kind}",
        $"{incident.Impact}",
        incident.Title,
        incident.EndedAt is null,
        incident.StartedAt,
        incident.EndedAt,
        MinutesOf(incident.StartedAt, incident.EndedAt ?? timeProvider.GetUtcNow()),
        incident.CheckTitles,
        incident.IsAutomatic,
        incident.AfterDeployAt,
        incident.DuringMaintenance,
        incident.AcknowledgedBy,
        incident.AcknowledgedAt,
        [.. incident.Updates.Select(update => new IncidentUpdate(update.At, $"{update.Phase}", update.Text, update.Author ?? "bit Fabric"))],
        [.. incident.Alerts.Select(alert => new AlertSent(alert.SentAt, $"{alert.Kind}", $"{alert.Channel}", alert.Target, alert.Succeeded,
            alert.Problem is { } why ? alert.ProblemStatusCode is { } code ? $"{why} (HTTP {code})" : $"{why}" : null))],
        incident.AgentPrompt);

    private static double MinutesOf(DateTimeOffset from, DateTimeOffset to) => Math.Round(Math.Max(0, (to - from).TotalMinutes), 1);

    private static double? Round(double? value, int digits) => value is { } number ? Math.Round(number, digits) : null;

    private static double Round(double value, int digits) => Math.Round(value, digits);

    private const string CacheWarning = "The home page's last answer came from a cache that ignored its unique query string, so its response time may not be what visitors wait for: the app's cache is set up wrong.";

    private static readonly JsonSerializerOptions resultJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Written here rather than by the host, so <c>/mcp</c> and the in-app assistant get the same compact JSON.</summary>
    private static JsonElement Result<T>(T value) => JsonSerializer.SerializeToElement(value, resultJson);
}
