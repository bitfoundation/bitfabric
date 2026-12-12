using System.Globalization;
using System.Text.Json;
using Bit.Fabric.Server.Api.Features.Growth;
using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Shared.Features.Growth;
using Bit.Fabric.Shared.Features.Growth.Dtos;
using Bit.Fabric.Shared.Features.Licensing;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// The growth page's Projects tab as the api gives it to a global admin (bitfabric-internal/specs/growth.md): the projects
/// made in a period of the viewer's days, newest first, a page at a time, CI's Trials left out as the counts leave them.
/// The growth api's clock is set to a day of a century long past, picked at random and a different century for each test,
/// so a period holds only the rows that test makes there.
/// </summary>
public partial class GrowthTests
{
    [TestMethod]
    public async Task TheProjectsTab_Should_ListThePeriodsProjects_NewestFirst_AndLeaveCiOut()
    {
        var now = RandomNoonIn(1500);
        var day = DateOnly.FromDateTime(now.UtcDateTime);

        await using var server = await StartServer(now);
        await using var admin = await SignInAsGlobalAdmin(server);

        var (older, newer, fromCi, demo, withoutTrial, lastMonth) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        try
        {
            await AddTrial(server, older, "Contoso.Shop", At(day.AddDays(-2), 10), options: new() { ["database"] = "PostgreSQL", ["aspire"] = "True" }, country: "NL");
            await AddTrial(server, newer, "Fabrikam.Crm", At(day.AddDays(-1), 9));
            await AddTrial(server, fromCi, "Ci.Run", At(day.AddDays(-1), 11), ci: "github-actions");
            await AddTrial(server, demo, "Demo.Todo", At(day.AddDays(-3), 10), ci: "github-actions");
            await AddTrial(server, lastMonth, "Northwind.Hub", At(day.AddDays(-10), 10));

            // A team licenses the demo, whose Trial CI asked for, and a project that never had a Trial.
            var team = await CreateTeam(admin, "Growth Labs");
            var licenses = admin.GetController<ILicenseController>();
            await licenses.Issue(new() { Project = demo, Name = "Demo.Todo", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
            await licenses.Issue(new() { Project = withoutTrial, Name = "Tailspin.Fleet", Commit = NewCommit(), TeamId = team, CliVersion = "11.0.0", TemplateVersion = "11.0.0-pre-24", Options = new() { ["module"] = "Admin" } }, TestContext.CancellationToken);
            await MoveLicense(server, demo, At(day.AddDays(-2), 15));
            await MoveLicense(server, withoutTrial, At(day.AddDays(-4), 10));

            var growth = admin.GetController<IGrowthController>();
            var week = await growth.GetProjects(GrowthPeriod.Week, "UTC", null, TestContext.CancellationToken);

            Assert.AreSequenceEqual(new[] { newer, older, demo, withoutTrial }, week.Projects.Select(project => project.Id).ToArray(),
                "Newest first; the Trial from CI with no License isn't a project, the licensed demo is.");
            Assert.AreEqual(4, week.Total);
            Assert.IsFalse(week.HasMore);

            // The tab lists the projects the Overview tab counts as made in the same period.
            var data = await growth.GetData("UTC", TestContext.CancellationToken);
            Assert.AreEqual(day, data.Today);
            Assert.AreEqual(week.Total, GrowthReport.Compute(data, GrowthPeriod.Week, CultureInfo.InvariantCulture.Calendar).ProjectsMade.Now);

            var contoso = week.Projects.Single(project => project.Id == older);
            Assert.AreEqual("Contoso.Shop", contoso.Name);
            Assert.AreEqual(At(day.AddDays(-2), 10), contoso.MadeOn);
            Assert.AreEqual(GrowthProjectStatus.Trial, contoso.Status);
            Assert.AreEqual(At(day.AddDays(28), 10), contoso.TrialEndsOn);
            Assert.IsNull(contoso.LicensedOn);
            Assert.IsEmpty(contoso.Teams);
            Assert.AreEqual("PostgreSQL", contoso.Options!["database"]);
            Assert.AreEqual("True", contoso.Options["aspire"]);
            Assert.AreEqual("NL", contoso.Country);

            var licensedDemo = week.Projects.Single(project => project.Id == demo);
            Assert.AreEqual(GrowthProjectStatus.Licensed, licensedDemo.Status);
            Assert.AreEqual(At(day.AddDays(-2), 15), licensedDemo.LicensedOn);
            Assert.AreSequenceEqual(new[] { "Growth Labs" }, licensedDemo.Teams, "The team, by its title.");
            Assert.IsNull(licensedDemo.Options, "Its bit CLI sent no options.");

            var tailspin = week.Projects.Single(project => project.Id == withoutTrial);
            Assert.AreEqual("Tailspin.Fleet", tailspin.Name, "Named by its License, with no Trial.");
            Assert.AreEqual(At(day.AddDays(-4), 10), tailspin.MadeOn, "Made by its first License.");
            Assert.AreEqual(GrowthProjectStatus.Licensed, tailspin.Status);
            Assert.IsNull(tailspin.TrialEndsOn);
            Assert.AreEqual("11.0.0", tailspin.CliVersion, "The versions its License came with, with no Trial.");
            Assert.AreEqual("11.0.0-pre-24", tailspin.TemplateVersion);
            Assert.AreEqual("Admin", tailspin.Options!["module"], "The options its License's link carried, with no Trial.");

            var month = await growth.GetProjects(GrowthPeriod.Month, "UTC", null, TestContext.CancellationToken);
            Assert.AreSequenceEqual(new[] { newer, older, demo, withoutTrial, lastMonth }, month.Projects.Select(project => project.Id).ToArray());
        }
        finally
        {
            await Remove(server, older, newer, fromCi, demo, withoutTrial, lastMonth);
        }
    }

    /// <summary>A period is the viewer's days up to today: 22:00 UTC is the next day in Tehran.</summary>
    [TestMethod]
    public async Task TheProjectsTab_Should_TakeThePeriodInTheViewersDays()
    {
        var now = RandomNoonIn(1600);
        var day = DateOnly.FromDateTime(now.UtcDateTime);

        await using var server = await StartServer(now);
        await using var admin = await SignInAsGlobalAdmin(server);

        var (firstOfWeek, eveningBefore, ended, lastYear) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        try
        {
            await AddTrial(server, firstOfWeek, "Contoso.Shop", At(day.AddDays(-6), 0).AddMinutes(30));
            await AddTrial(server, eveningBefore, "Fabrikam.Crm", At(day.AddDays(-7), 22));
            await AddTrial(server, ended, "Northwind.Hub", At(day.AddDays(-40), 10));
            await AddTrial(server, lastYear, "Litware.School", At(day.AddDays(-200), 10));

            var growth = admin.GetController<IGrowthController>();

            async Task<Guid[]> Ids(GrowthPeriod period, string timeZone) => [.. (await growth.GetProjects(period, timeZone, null, TestContext.CancellationToken)).Projects.Select(project => project.Id)];

            Assert.AreSequenceEqual(new[] { firstOfWeek }, await Ids(GrowthPeriod.Week, "UTC"), "The week starts on the first of its 7 days.");
            Assert.AreSequenceEqual(new[] { firstOfWeek, eveningBefore }, await Ids(GrowthPeriod.Week, "Asia/Tehran"), "22:00 UTC is the next day in Tehran.");
            Assert.AreSequenceEqual(new[] { firstOfWeek, eveningBefore }, await Ids(GrowthPeriod.Month, "UTC"));
            Assert.AreSequenceEqual(new[] { firstOfWeek, eveningBefore, ended }, await Ids(GrowthPeriod.Quarter, "UTC"));
            Assert.AreSequenceEqual(new[] { firstOfWeek, eveningBefore, ended, lastYear }, await Ids(GrowthPeriod.Year, "UTC"));
            CollectionAssert.IsSubsetOf(new[] { firstOfWeek, eveningBefore, ended, lastYear }, await Ids(GrowthPeriod.All, "UTC"), "Everything up to today.");

            var quarter = await growth.GetProjects(GrowthPeriod.Quarter, "UTC", null, TestContext.CancellationToken);
            Assert.AreEqual(GrowthProjectStatus.TrialEnded, quarter.Projects.Single(project => project.Id == ended).Status, "Its Trial ended 10 days ago, with no License.");
            Assert.AreEqual(GrowthProjectStatus.Trial, quarter.Projects.Single(project => project.Id == firstOfWeek).Status);
        }
        finally
        {
            await Remove(server, firstOfWeek, eveningBefore, ended, lastYear);
        }
    }

    [TestMethod]
    public async Task TheProjectsTab_Should_PageTheProjects_PastTheOnesAlreadyRead()
    {
        var now = RandomNoonIn(1700);
        var day = DateOnly.FromDateTime(now.UtcDateTime);

        await using var server = await StartServer(now);
        await using var admin = await SignInAsGlobalAdmin(server);

        // Two more than a page, an hour apart, the newest first.
        var projects = Enumerable.Range(0, GrowthProjectsDto.PageSize + 2).Select(_ => Guid.NewGuid()).ToArray();

        try
        {
            for (var index = 0; index < projects.Length; index++)
            {
                await AddTrial(server, projects[index], $"Contoso.App{index}", At(day, 11).AddHours(-index));
            }

            var growth = admin.GetController<IGrowthController>();
            var first = await growth.GetProjects(GrowthPeriod.Week, "UTC", null, TestContext.CancellationToken);
            var second = await growth.GetProjects(GrowthPeriod.Week, "UTC", first.Projects.Length, TestContext.CancellationToken);

            Assert.HasCount(GrowthProjectsDto.PageSize, first.Projects);
            Assert.IsTrue(first.HasMore);
            Assert.AreEqual(projects.Length, first.Total);

            Assert.HasCount(2, second.Projects);
            Assert.IsFalse(second.HasMore);
            Assert.AreEqual(projects.Length, second.Total);

            Assert.AreSequenceEqual(projects, first.Projects.Concat(second.Projects).Select(project => project.Id).ToArray(), "Every project once, newest first.");
        }
        finally
        {
            await Remove(server, projects);
        }
    }

    /// <summary>The server, with the growth api's clock at <paramref name="now"/>; everything else keeps the real one.</summary>
    private async Task<AppTestServer> StartServer(DateTimeOffset now)
    {
        var server = new AppTestServer();

        // The global admin's account licenses several projects of its own.
        await server.Build(configureTestApiAppServices: services => services.Replace(ServiceDescriptor.Scoped(provider => ActivatorUtilities.CreateInstance<GrowthService>(provider, new FixedClock(now)))),
                           configureTestConfiguration: configuration => configuration["Licensing:FreeLicenses"] = "10")
                    .Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>A Trial as bit new's request leaves it, written directly so a test can make many without the rate limit.</summary>
    private async Task AddTrial(AppTestServer server, Guid project, string name, DateTimeOffset issuedOn, string? ci = null, Dictionary<string, string>? options = null, string? country = null)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.ProjectTrials.AddAsync(new ProjectTrial
        {
            Id = project,
            Name = name,
            FirstCommit = NewCommit(),
            IssuedOn = issuedOn,
            ExpiresOn = issuedOn.AddDays(30),
            Document = "trial",
            Ci = ci,
            Options = options is null ? null : JsonSerializer.Serialize(options),
            Country = country
        }, TestContext.CancellationToken);

        await dbContext.SaveChangesAsync(TestContext.CancellationToken);
    }

    /// <summary>Noon of a day of the century from <paramref name="century"/>, before any test's rows of today or of the 1900s.</summary>
    private static DateTimeOffset RandomNoonIn(int century) => new(new DateOnly(century, 1, 1).AddDays(Random.Shared.Next(365, 365 * 99)).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
