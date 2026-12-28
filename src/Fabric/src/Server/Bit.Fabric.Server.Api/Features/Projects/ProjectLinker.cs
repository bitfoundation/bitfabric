using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Features.Projects.Models;

namespace Bit.Fabric.Server.Api.Features.Projects;

/// <summary>
/// Links an environment to the project its app says it is (bitfabric-internal/specs/monitoring.md, The approval links an
/// app to a project), after every round that read the app's report, the first round of connecting included. Only the
/// report, which the app's own approval lets bit Fabric read, links an app to an id; nothing is guessed from names or
/// addresses. It runs in background jobs, so every query names its team and ignores the tenant filter.
/// </summary>
public partial class ProjectLinker(AppDbContext dbContext, ProjectAddressProbe addressProbe, TimeProvider timeProvider, ILogger<ProjectLinker> logger)
{
    public async Task Link(ProjectMonitoring monitoring, Guid reportedProjectId, CancellationToken cancellationToken)
    {
        var tenantId = monitoring.TenantId;

        var project = await dbContext.Projects.IgnoreQueryFilters()
            .FirstAsync(project => project.TenantId == tenantId && project.Id == monitoring.ProjectId, cancellationToken);

        if (project.BitProjectId == reportedProjectId)
            return;

        var other = await dbContext.Projects.IgnoreQueryFilters()
            .FirstOrDefaultAsync(other => other.TenantId == tenantId && other.BitProjectId == reportedProjectId && other.Id != project.Id, cancellationToken);

        try
        {
            if (other is not null)
            {
                await Move(monitoring, project, other, cancellationToken);
            }
            else if (project.BitProjectId is null || await MayFollow(project, monitoring, cancellationToken))
            {
                project.BitProjectId = reportedProjectId;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await SplitOff(monitoring, project, reportedProjectId, cancellationToken);
            }
        }
        catch (DbUpdateException exp)
        {
            // Another round linked the same id a moment ago (the team's ids are unique); the next round sees it done.
            LogLinkRaced(logger, monitoring.Id, exp.Message);
            dbContext.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Whether a project with another id takes the one its app reports now: only while it holds no license, which names
    /// its id, and no other environment of it still reports the id it has. A demo made again on each deploy gets a new id
    /// until its fixed one is set (bitfabric-internal/specs/product.md, The template's demos keep one identity).
    /// </summary>
    private async Task<bool> MayFollow(Project project, ProjectMonitoring monitoring, CancellationToken cancellationToken)
        => await dbContext.IssuedLicenses.IgnoreQueryFilters().AnyAsync(license => license.TenantId == project.TenantId && license.ProjectId == project.Id, cancellationToken) is false
           && await dbContext.Monitorings.IgnoreQueryFilters().AnyAsync(other => other.TenantId == project.TenantId && other.ProjectId == project.Id && other.Id != monitoring.Id && other.ReportedProjectId == project.BitProjectId, cancellationToken) is false;

    /// <summary>
    /// The environment joins the project of the id its app reports. Every table of its history is keyed by the environment,
    /// so only its project changes. A project left with no environment and no license goes.
    /// </summary>
    private async Task Move(ProjectMonitoring monitoring, Project from, Project to, CancellationToken cancellationToken)
    {
        var tenantId = monitoring.TenantId;

        var environments = await dbContext.Monitorings.IgnoreQueryFilters()
            .Where(other => other.TenantId == tenantId && other.ProjectId == to.Id)
            .Select(other => new { other.Id, other.Environment })
            .ToListAsync(cancellationToken);

        bool IsTaken(string? name) => environments.Any(other => string.Equals(other.Environment, name, StringComparison.OrdinalIgnoreCase));

        // One of each environment in a project: a second Production takes its address's host as its name, as far as a name
        // holds it, or the end of its id when that is taken too, as by the same host on another port.
        if (IsTaken(monitoring.Environment))
        {
            var host = ProjectProber.Truncate(new Uri(monitoring.Address!).Host, 50);
            monitoring.Environment = IsTaken(host) ? monitoring.Id.ToString("N")[^8..] : host;
        }

        monitoring.ProjectId = to.Id;
        monitoring.Project = to;
        monitoring.Name = ProjectMonitoring.NameOf(to.Name, monitoring.Environment);

        await dbContext.SaveChangesAsync(cancellationToken);

        // A project made on the license page has only bit.json's name; the name the team gave the app is better, unless it is
        // another app's, whose project stays.
        if (await RemoveIfEmpty(tenantId, from.Id, cancellationToken) && environments.Count is 0)
        {
            to.Name = from.Name;
            monitoring.Name = ProjectMonitoring.NameOf(to.Name, monitoring.Environment);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        LogMoved(logger, monitoring.Id, from.Id, to.Id);
    }

    /// <summary>A project goes with its last environment, unless it holds a license, which names it. True when it went.</summary>
    public async Task<bool> RemoveIfEmpty(Guid tenantId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await dbContext.Projects.IgnoreQueryFilters()
                .FirstOrDefaultAsync(project => project.TenantId == tenantId && project.Id == projectId
                                                && project.Monitorings.Any() == false && project.Licenses.Any() == false, cancellationToken) is not { } emptied)
            return false;

        dbContext.Projects.Remove(emptied);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// The environment's app is another codebase than its project, which keeps its own id, as todo.bitfabric.co was when it
    /// was added on bit AdminPanel's page as its Test (bitfoundation/bitfabric#267): it leaves for a project of its own, named
    /// and set up as adding it as a new project would (See ProjectAddressProbe.Probe). Its history goes with it.
    /// </summary>
    private async Task SplitOff(ProjectMonitoring monitoring, Project from, Guid reportedProjectId, CancellationToken cancellationToken)
    {
        var (app, _) = await addressProbe.Probe(monitoring.Address, cancellationToken);

        Project to = new()
        {
            Id = Guid.CreateSequentialGuid(),
            TenantId = monitoring.TenantId,
            Name = app.AppTitle ?? ProjectProber.Truncate(new Uri(monitoring.Address!).Host, 100),
            BitProjectId = reportedProjectId,
            CreatedOn = timeProvider.GetUtcNow()
        };
        await dbContext.Projects.AddAsync(to, cancellationToken);

        monitoring.Environment = app.Environment ?? monitoring.Environment;
        monitoring.ProjectId = to.Id;
        monitoring.Project = to;
        monitoring.Name = ProjectMonitoring.NameOf(to.Name, monitoring.Environment);

        await dbContext.SaveChangesAsync(cancellationToken);

        LogSplitOff(logger, monitoring.Id, from.Id, to.Id);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Monitoring {MonitoringId} moved from project {From} to {To}, the project of the id its app reports.")]
    private static partial void LogMoved(ILogger logger, Guid monitoringId, Guid from, Guid to);

    [LoggerMessage(Level = LogLevel.Information, Message = "Monitoring {MonitoringId} left project {From} for a project of its own, {To}, since its app reports another id.")]
    private static partial void LogSplitOff(ILogger logger, Guid monitoringId, Guid from, Guid to);

    [LoggerMessage(Level = LogLevel.Information, Message = "Linking monitoring {MonitoringId} raced another round: {Problem}")]
    private static partial void LogLinkRaced(ILogger logger, Guid monitoringId, string problem);
}
