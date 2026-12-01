using System.Diagnostics.Metrics;
using System.Text.RegularExpressions;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Server.Api.Features.Growth;

/// <summary>
/// The server's business numbers, as OpenTelemetry metrics on the app's own meter (bitfabric-internal/specs/growth.md,
/// Business metrics): accounts made and signed in, projects' Trials and Licenses, apps connected and lost, scans, incidents,
/// status pages followed and the AI evaluations of bit Fabric. Each is a count with a few tags of a fixed set of values, never an id, a name, an
/// address or anything else that leads to a person or a project, so the figures need no analytics script and no consent.
/// The browser's side is Client.Core's SiteMetrics.
/// </summary>
public static partial class GrowthMetrics
{
    public const string ViaForm = "form";

    /// <summary>Made when someone signs in for the first time with a code sent to their email or phone (See SignInModalService).</summary>
    public const string ViaSignIn = "sign_in";

    public const string ViaExternal = "external";

    public const string ViaInvitation = "invitation";

    private static readonly Counter<long> signUps = Meter.Current.CreateCounter<long>("account.sign_ups", "{account}", "Accounts made, by how.");

    private static readonly Counter<long> signIns = Meter.Current.CreateCounter<long>("account.sign_ins", "{sign_in}", "Sign-ins that succeeded, by the method of their first step.");

    private static readonly Counter<long> trials = Meter.Current.CreateCounter<long>("licensing.trials", "{trial}", "Projects' Trials, each counted the first time its project asks.");

    private static readonly Counter<long> licenses = Meter.Current.CreateCounter<long>("licensing.licenses", "{license}", "Licenses teams got for their projects.");

    private static readonly Counter<long> connects = Meter.Current.CreateCounter<long>("monitoring.connects", "{connect}", "Approvals of bit Fabric's access to an app: started, and approved.");

    private static readonly Counter<long> disconnections = Meter.Current.CreateCounter<long>("monitoring.disconnections", "{environment}", "Environments bit Fabric stopped reading: the team disconnected it, or its connection was lost.");

    private static readonly Histogram<double> scanDuration = Meter.Current.CreateHistogram<double>("monitoring.scan.duration", "s", "Scans that ran, from their start to their end.", tags: null,
        advice: new() { HistogramBucketBoundaries = [1, 5, 15, 30, 60, 120, 300, 600, 1_200] });

    private static readonly Counter<long> incidents = Meter.Current.CreateCounter<long>("monitoring.incidents", "{incident}", "Incidents opened and resolved outside maintenance.");

    private static readonly Counter<long> statusPageFollows = Meter.Current.CreateCounter<long>("status_page.follows", "{follow}", "Visitors of a status page who turned on its notifications.");

    private static readonly Counter<long> evaluations = Meter.Current.CreateCounter<long>("evaluation.outcomes", "{evaluation}", "AI evaluations of bit Fabric that ended, by whether they convinced the visitor.");

    /// <param name="via">One of the Via constants.</param>
    /// <param name="provider">The external sign-in's scheme, such as Google or GitHub, which bit Fabric's own settings name.</param>
    public static void AccountCreated(string via, string? provider = null)
    {
        TagList tags = new() { { "account.sign_up.via", via } };

        if (provider is not null)
        {
            tags.Add("account.sign_up.provider", provider.ToLowerInvariant());
        }

        signUps.Add(1, tags);
    }

    /// <param name="method">The first step's method the session keeps: Password, Email, Sms, Push, External or WebAuthn.</param>
    public static void SignedIn(string? method, bool twoFactor)
        => signIns.Add(1, new TagList { { "account.sign_in.method", SnakeCase(method ?? "unknown") }, { "account.sign_in.two_factor", twoFactor } });

    /// <summary>
    /// A Trial bit CLI asked for, once it is saved. Its template options stay out: they are as many names and values as a
    /// request sends, and together they would tell one project from another.
    /// </summary>
    public static void TrialStarted(ProjectTrial trial)
        => trials.Add(1, new TagList
        {
            // A Trial asked for from CI is left out of the figures (bitfabric-internal/specs/growth.md, Only real projects count).
            { "licensing.trial.ci", trial.Ci is not null },
            // The two-letter code the Trial keeps, only when bit CLI shared the options it was made with.
            { "licensing.trial.country", trial.Country ?? "unknown" }
        });

    /// <param name="newProject">The License made the team's project, which the team didn't have.</param>
    /// <param name="licensedBefore">The team's project already had a License: it is renewed, or moved to a new repository.</param>
    /// <param name="trial">The Trial of the project's codebase, if it had one.</param>
    public static void LicenseIssued(IssuedLicense license, bool newProject, bool licensedBefore, ProjectTrial? trial)
        => licenses.Add(1, new TagList
        {
            { "licensing.license.plan", license.Plan ?? "unknown" },
            { "licensing.license.kind", newProject ? "new_project" : licensedBefore ? "again" : "first" },
            { "licensing.license.trial", trial is null ? "none" : trial.Ci is not null ? "automated" : trial.ExpiresOn > license.IssuedOn ? "running" : "ended" }
        });

    /// <param name="approved">False when bit Fabric sends the person to their app to approve, true once the app has approved.</param>
    /// <param name="isReconnect">The environment was connected before.</param>
    /// <param name="joinsProject">The environment joins a project the team already has.</param>
    public static void Connect(bool approved, bool isReconnect, bool joinsProject, string? environment)
        => connects.Add(1, new TagList
        {
            { "monitoring.connect.step", approved ? "approved" : "started" },
            { "monitoring.connect.kind", isReconnect ? "reconnect" : joinsProject ? "new_environment" : "new_project" },
            { "monitoring.environment", EnvironmentOf(environment) }
        });

    /// <param name="problem">The stored connection problem (See ProjectConnectionProblems), or null when the team disconnected it.</param>
    public static void Disconnected(string? problem, string? environment)
        => disconnections.Add(1, new TagList
        {
            { "monitoring.disconnection.reason", problem is null ? "disconnected" : SnakeCase(ProjectConnectionProblems.CodeOf(problem) ?? "unknown") },
            { "monitoring.environment", EnvironmentOf(environment) }
        });

    public static void ScanEnded(ProjectScan scan)
    {
        if (scan.StartedAt is not { } startedAt || scan.FinishedAt is not { } finishedAt)
            return;

        scanDuration.Record(Math.Max(0, (finishedAt - startedAt).TotalSeconds), new TagList
        {
            { "monitoring.scan.kind", SnakeCase(scan.Kind.ToString()) },
            { "monitoring.scan.trigger", SnakeCase(scan.Trigger.ToString()) },
            { "monitoring.scan.outcome", SnakeCase(scan.Outcome?.ToString() ?? "unknown") },
            { "monitoring.scan.verdict", scan.Verdict is { } verdict ? SnakeCase(verdict.ToString()) : "none" }
        });
    }

    public static void IncidentChanged(ProjectAlertKind change, ProjectIncident incident)
        => incidents.Add(1, new TagList
        {
            { "monitoring.incident.change", SnakeCase(change.ToString()) },
            { "monitoring.incident.impact", SnakeCase(incident.Impact.ToString()) }
        });

    public static void StatusPageFollowed() => statusPageFollows.Add(1);

    public static void EvaluationEnded(EvaluationSource source, EvaluationConvinced convinced, bool kept)
        => evaluations.Add(1, new TagList
        {
            { "evaluation.source", SnakeCase(source.ToString()) },
            { "evaluation.convinced", SnakeCase(convinced.ToString()) },
            { "evaluation.kept", kept }
        });

    /// <summary>
    /// An environment's name as one of four values: a team names its own environments, and a free text would put a name of
    /// theirs into the figures and give every team a series of its own.
    /// </summary>
    public static string EnvironmentOf(string? environment) => environment?.Trim().ToLowerInvariant() switch
    {
        null or "" or "production" or "prod" => "production",
        "test" or "testing" => "test",
        "staging" or "stage" => "staging",
        _ => "other"
    };

    /// <summary>A code or an enum value such as DomainAndCertificate as domain_and_certificate, as OpenTelemetry writes values.</summary>
    public static string SnakeCase(string value) => UpperCase().Replace(value, "_$1").TrimStart('_').ToLowerInvariant();

    [GeneratedRegex("([A-Z])")]
    private static partial Regex UpperCase();
}
