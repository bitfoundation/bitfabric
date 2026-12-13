using Bit.Fabric.Shared.Features.Growth;
using Bit.Fabric.Shared.Features.Growth.Dtos;

namespace Bit.Fabric.Server.Api.Features.Growth;

public partial class GrowthService
{
    /// <summary>
    /// The projects made in <paramref name="period"/>, newest first, a page at a time: the ones <see cref="GetData"/> counts
    /// as made on the period's days in the viewer's zone, CI's Trials left out the same way, each with its name, where it
    /// stands, the teams that hold its License, and the options, country and bit CLI and bit Boilerplate versions its Trial
    /// kept, or with no Trial its Licenses (the growth page's Projects tab, bitfabric-internal/specs/growth.md).
    /// </summary>
    public async Task<GrowthProjectsDto> GetProjects(GrowthPeriod period, string? timeZone, int skip, int take, CancellationToken cancellationToken)
    {
        var (zone, _) = Zone(timeZone);
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        var trials = dbContext.ProjectTrials.AsNoTracking();
        var licenses = dbContext.IssuedLicenses.IgnoreQueryFilters().AsNoTracking();

        // Each codebase's first License, whichever team holds it.
        var firstLicenses = licenses.Where(license => license.Project!.BitProjectId != null)
                                    .GroupBy(license => license.Project!.BitProjectId!.Value)
                                    .Select(group => new { Id = group.Key, On = group.Min(license => license.IssuedOn) });

        var licensedIds = firstLicenses.Select(first => first.Id);

        // Made by its Trial, one from CI only once the codebase holds a License, or by its first License when it had none.
        var until = StartOf(today.AddDays(1), zone);

        var made = trials.Where(trial => trial.Ci == null || licensedIds.Contains(trial.Id))
                         .Select(trial => new { trial.Id, On = trial.IssuedOn })
                         .Concat(firstLicenses.Where(first => trials.Any(trial => trial.Id == first.Id) == false))
                         .Where(project => project.On < until);

        if (period is not GrowthPeriod.All)
        {
            var since = StartOf(today.AddDays(1 - GrowthReport.Days(period)), zone);

            made = made.Where(project => project.On >= since);
        }

        var total = await made.CountAsync(cancellationToken);

        var page = await made.OrderByDescending(project => project.On)
                             .ThenBy(project => project.Id)
                             .Skip(skip)
                             .Take(take)
                             .ToListAsync(cancellationToken);

        var ids = page.Select(project => project.Id).ToList();

        var trialOf = await trials.Where(trial => ids.Contains(trial.Id))
                                  .Select(trial => new { trial.Id, trial.Name, trial.ExpiresOn, trial.Options, trial.Country, trial.CliVersion, trial.TemplateVersion })
                                  .ToDictionaryAsync(trial => trial.Id, cancellationToken);

        var licensesOf = (await licenses.Where(license => license.Project!.BitProjectId != null && ids.Contains(license.Project.BitProjectId.Value))
                                        .Select(license => new
                                        {
                                            Id = license.Project!.BitProjectId!.Value,
                                            license.IssuedOn,
                                            Project = license.Project.Name,
                                            license.Tenant!.Title,
                                            license.Tenant.Name,
                                            license.CliVersion,
                                            license.TemplateVersion,
                                            license.Options,
                                            license.Country
                                        })
                                        .ToListAsync(cancellationToken))
                         .OrderBy(license => license.IssuedOn)
                         .ToLookup(license => license.Id);

        return new()
        {
            Total = total,
            HasMore = skip + page.Count < total,
            Projects = [.. page.Select(project =>
            {
                trialOf.TryGetValue(project.Id, out var trial);
                var held = licensesOf[project.Id].ToArray();

                return new GrowthProjectDto
                {
                    Id = project.Id,
                    Name = trial?.Name ?? held.FirstOrDefault()?.Project,
                    MadeOn = project.On,
                    Status = held.Length > 0 ? GrowthProjectStatus.Licensed : trial?.ExpiresOn > now ? GrowthProjectStatus.Trial : GrowthProjectStatus.TrialEnded,
                    TrialEndsOn = trial?.ExpiresOn,
                    LicensedOn = held.FirstOrDefault()?.IssuedOn,
                    Teams = [.. held.Select(license => string.IsNullOrWhiteSpace(license.Title) ? license.Name! : license.Title).Distinct()],
                    Options = (trial is null ? held.FirstOrDefault(license => license.Options is not null)?.Options : trial.Options) is { } options
                        ? JsonSerializer.Deserialize(options, AppJsonContext.Default.DictionaryStringString)
                        : null,
                    Country = trial is null ? held.FirstOrDefault(license => license.Options is not null)?.Country : trial.Country,
                    CliVersion = trial is null ? held.FirstOrDefault()?.CliVersion : trial.CliVersion,
                    TemplateVersion = trial is null ? held.FirstOrDefault()?.TemplateVersion : trial.TemplateVersion
                };
            })]
        };
    }

    /// <summary>When <paramref name="day"/> starts in <paramref name="zone"/>: an hour later on a day whose clocks skip midnight.</summary>
    private static DateTimeOffset StartOf(DateOnly day, TimeZoneInfo zone)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);

        if (zone.IsInvalidTime(start))
        {
            start = start.AddHours(1);
        }

        return new(TimeZoneInfo.ConvertTimeToUtc(start, zone), TimeSpan.Zero);
    }
}
