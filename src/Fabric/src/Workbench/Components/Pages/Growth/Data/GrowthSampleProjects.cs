using Bit.Fabric.Shared.Features.Growth;
using Bit.Fabric.Shared.Features.Growth.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.Growth.Data;

/// <summary>
/// A sample world's projects as the Projects tab lists them (GrowthService.GetProjects): the ones made in a period, newest
/// first, a page at a time, each with a made-up name, team, country and template options that stay the same on every run.
/// </summary>
public static class GrowthSampleProjects
{
    private static readonly string[] Companies = ["Contoso", "Fabrikam", "Northwind", "Tailspin", "Wingtip", "Litware", "Proseware", "Woodgrove", "Coho", "Lucerne", "Alpine", "Trey", "Adatum", "Relecloud"];

    private static readonly string[] Apps = ["Shop", "Clinic", "Portal", "Admin", "Booking", "Crm", "Hub", "Tracker", "Payroll", "Fleet", "School", "Inventory"];

    private static readonly string[] TeamWords = ["Labs", "Studio", "Software", "Digital", "Works", "Systems", "Group", "Partners"];

    private static readonly string[] Countries = ["NL", "IR", "US", "DE", "IN", "BR", "GB", "TR", "FR", "CA", "AU", "PL"];

    private static readonly string[] Databases = ["PostgreSQL", "SqlServer", "Sqlite", "MySql", "Cosmos"];

    private static readonly string[] Storages = ["Local", "S3", "AzureBlobStorage"];

    private static readonly string[] Modules = ["None", "None", "Admin", "Sales"];

    public static GrowthProjectsDto Page(GrowthSampleWorld world, GrowthPeriod period, int skip)
    {
        var from = period is GrowthPeriod.All ? DateOnly.MinValue : world.Today.AddDays(1 - GrowthReport.Days(period));

        var made = world.Projects.Select((project, index) => Describe(project, index, world.Today))
                                 .Where(project => DateOnly.FromDateTime(project.MadeOn.UtcDateTime) >= from)
                                 .OrderByDescending(project => project.MadeOn)
                                 .ThenBy(project => project.Id)
                                 .ToArray();

        var page = made.Skip(skip).Take(GrowthProjectsDto.PageSize).ToArray();

        return new() { Projects = page, Total = made.Length, HasMore = skip + page.Length < made.Length };
    }

    private static GrowthProjectDto Describe(GrowthSampleProject project, int index, DateOnly today)
    {
        var madeOn = project.TrialStartedOn ?? project.LicensedOn ?? project.MadeOn;
        var at = new DateTimeOffset(madeOn.ToDateTime(new TimeOnly(8 + index % 12, index * 7 % 60)), TimeSpan.Zero);
        var trialEndsOn = project.TrialStartedOn is null ? (DateTimeOffset?)null : at.AddDays(GrowthSamples.TrialDays);

        // About two in three share what they pick with bit CLI; a project licensed without a Trial has nothing to share.
        var shares = project.TrialStartedOn is not null && index % 3 is not 2;

        return new()
        {
            Id = new Guid(index, 0x6b2a, 0x4c11, [0x9e, 0x10, 0x5a, 0x7d, 0x21, 0x3c, 0x48, 0x90]),
            Name = $"{Companies[index % Companies.Length]}.{Apps[(index * 5 + index / Companies.Length) % Apps.Length]}",
            MadeOn = at,
            Status = project.LicensedOn is not null ? GrowthProjectStatus.Licensed
                : project.TrialEndsOn > today ? GrowthProjectStatus.Trial : GrowthProjectStatus.TrialEnded,
            TrialEndsOn = trialEndsOn,
            LicensedOn = project.LicensedOn is { } licensedOn ? new DateTimeOffset(licensedOn.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero) : null,
            Teams = project.TeamId is { } team ? [TeamName(team)] : [],
            Options = shares ? Options(index) : null,
            Country = shares ? Countries[index * 7 % Countries.Length] : null
        };
    }

    /// <summary>A made-up team name, the same for the same team on every run.</summary>
    private static string TeamName(int team) => $"{Companies[team * 5 % Companies.Length]} {TeamWords[team / Companies.Length % TeamWords.Length]}" + (team < Companies.Length * TeamWords.Length ? "" : $" {team / (Companies.Length * TeamWords.Length) + 1}");

    /// <summary>The options bit new asks for, as bit CLI sends them: a value each, True or False for one that is on or off.</summary>
    private static Dictionary<string, string> Options(int index) => new()
    {
        ["framework"] = "net11.0",
        ["database"] = Databases[index % Databases.Length],
        ["filesStorage"] = Storages[index / 2 % Storages.Length],
        ["api"] = index % 4 is 0 ? "Standalone" : "Integrated",
        ["module"] = Modules[index / 3 % Modules.Length],
        ["multitenant"] = (index % 5 is 0).ToString(),
        ["captcha"] = index % 6 is 0 ? "reCaptcha" : "None",
        ["aspire"] = (index % 3 is not 1).ToString(),
        ["redis"] = (index % 4 is 1).ToString(),
        ["notification"] = (index % 2 is 0).ToString(),
        ["sample"] = (index % 7 is 3).ToString(),
        ["sentry"] = (index % 8 is 5).ToString(),
        ["appInsights"] = "False",
        ["offlineDb"] = (index % 9 is 4).ToString()
    };
}
