using System.Security.Claims;
using Bit.BlazorUI;
using Bit.Fabric.Client.Core.Components.Pages.Management.Growth;
using Bit.Fabric.Shared.Features.Growth;
using Bit.Fabric.Shared.Features.Growth.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// The growth page (bitfabric-internal/specs/growth.md) rendered in memory on a stand-in of its api: the figures it reads,
/// another period built from the same counts with no second request, the one line on automated runs, an empty start, a
/// failed load, and the Projects tab's cards. GrowthPageUITests opens it in a browser.
/// </summary>
[TestClass, TestCategory("UITest")]
public class GrowthPageTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    private static readonly DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

    [TestMethod]
    public async Task TheGrowthPage_Should_ShowTheFigures_AndBuildAnotherPeriodFromTheSameCounts()
    {
        var growth = A.Fake<IGrowthController>();
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).Returns(Sample());

        await using var server = await StartServer(growth);
        await using var ctx = server.CreateBunitContext();

        var cut = await Render(ctx);

        cut.WaitForAssertion(() => Assert.AreEqual("17", cut.Find(".hero-value").TextContent.Trim()));
        Assert.Contains(AppStrings.GrowthWindowMonth, cut.Markup);
        Assert.Contains(AppStrings.GrowthRealOnly, cut.Markup, "The one line on automated runs.");
        Assert.Contains(AppStrings.GrowthLicensedProjects, cut.Markup);
        Assert.Contains(AppStrings.GrowthTeamsWithLicense, cut.Markup);
        Assert.Contains(AppStrings.GrowthInProduction, cut.Markup);
        Assert.Contains("40%", cut.Find(".flow").TextContent, "4 of the 10 Trials that ended in the month got a License.");
        Assert.Contains("10", cut.Find(".flow").TextContent);

        cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.GrowthAll).Click();

        cut.WaitForAssertion(() => Assert.Contains(string.Format(AppStrings.GrowthWindowAll, ""), cut.Markup));
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestMethod]
    public async Task TheGrowthPage_Should_SayThereIsNoProjectYet_WithNoPeriodToPick()
    {
        var growth = A.Fake<IGrowthController>();
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).Returns(new GrowthDataDto { Today = today });

        await using var server = await StartServer(growth);
        await using var ctx = server.CreateBunitContext();

        var cut = await Render(ctx);

        cut.WaitForAssertion(() => Assert.Contains(AppStrings.GrowthEmptyTitle, cut.Markup));
        Assert.IsEmpty(cut.FindAll(".growth-periods"));
    }

    [TestMethod]
    public async Task TheGrowthPage_Should_SayItCouldntLoad_AndLoadAgainOnTryAgain()
    {
        var growth = A.Fake<IGrowthController>();
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).Throws(new HttpRequestException("down")).Once().Then.Returns(Sample());

        await using var server = await StartServer(growth);
        await using var ctx = server.CreateBunitContext();

        var cut = await Render(ctx);

        cut.WaitForAssertion(() => Assert.Contains(AppStrings.GrowthError, cut.Markup));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.GrowthRetry).Click();

        cut.WaitForAssertion(() => Assert.AreEqual("17", cut.Find(".hero-value").TextContent.Trim()));
    }

    /// <summary>The Projects tab: the period's projects as cards, counted in its header, and read again for another period.</summary>
    [TestMethod]
    public async Task TheProjectsTab_Should_ShowThePeriodsProjects_AndReadThemAgainForAnotherPeriod()
    {
        var growth = A.Fake<IGrowthController>();
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).Returns(Sample());
        A.CallTo(() => growth.GetProjects(A<GrowthPeriod>._, A<string?>._, A<int?>._, A<CancellationToken>._)).Returns(Projects());

        await using var server = await StartServer(growth);
        await using var ctx = server.CreateBunitContext();

        var cut = await Render(ctx);

        cut.WaitForAssertion(() => Assert.AreEqual("17", cut.Find(".hero-value").TextContent.Trim()));
        var projectsTab = cut.FindAll("[role=tab]").Single(tab => tab.TextContent.Contains(AppStrings.GrowthProjects));
        Assert.Contains("12", projectsTab.TextContent, "The month's projects made, as the Overview tab counts them.");
        A.CallTo(() => growth.GetProjects(A<GrowthPeriod>._, A<string?>._, A<int?>._, A<CancellationToken>._)).MustNotHaveHappened();

        projectsTab.Click();

        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll(".project")));
        var (licensed, inTrial) = (cut.FindAll(".project")[0].TextContent, cut.FindAll(".project")[1].TextContent);

        Assert.Contains("Contoso.Shop", licensed);
        Assert.Contains(AppStrings.GrowthStateLicensed, licensed);
        Assert.Contains("Growth Labs", licensed);
        Assert.AreEqual("PostgreSQL|aspire", string.Join("|", cut.FindAll(".project")[0].QuerySelectorAll(".choice").Select(choice => choice.TextContent.Trim())),
            "A value, then an option that is on; one that is off or None isn't shown.");

        Assert.Contains("Fabrikam.Crm", inTrial);
        Assert.Contains(AppStrings.GrowthStateRunning, inTrial);
        Assert.Contains(AppStrings.GrowthProjectNoOptions, inTrial);

        A.CallTo(() => growth.GetProjects(GrowthPeriod.Month, A<string?>._, 0, A<CancellationToken>._)).MustHaveHappenedOnceExactly();

        cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.GrowthWeek).Click();

        cut.WaitForAssertion(() => A.CallTo(() => growth.GetProjects(GrowthPeriod.Week, A<string?>._, 0, A<CancellationToken>._)).MustHaveHappenedOnceExactly());
    }

    /// <summary>
    /// A project made while the list is open pushes the others along, so the next page starts with one that is on the screen
    /// already. The list shows it again and goes on.
    /// </summary>
    [TestMethod]
    public async Task TheProjectsTab_Should_GoOn_WhenTheNextPageRepeatsAProject()
    {
        var firstPage = Projects();
        firstPage.HasMore = true;
        var nextPage = Projects();
        nextPage.Projects[0] = firstPage.Projects[^1];

        var growth = A.Fake<IGrowthController>();
        A.CallTo(() => growth.GetData(A<string?>._, A<CancellationToken>._)).Returns(Sample());
        A.CallTo(() => growth.GetProjects(A<GrowthPeriod>._, A<string?>._, 0, A<CancellationToken>._)).Returns(firstPage);
        A.CallTo(() => growth.GetProjects(A<GrowthPeriod>._, A<string?>._, firstPage.Projects.Length, A<CancellationToken>._)).Returns(nextPage);

        await using var server = await StartServer(growth);
        await using var ctx = server.CreateBunitContext();

        var cut = await Render(ctx);

        cut.WaitForAssertion(() => Assert.AreEqual("17", cut.Find(".hero-value").TextContent.Trim()));
        cut.FindAll("[role=tab]").Single(tab => tab.TextContent.Contains(AppStrings.GrowthProjects)).Click();
        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll(".project")));

        var list = cut.FindComponent<BitInfiniteScrolling<GrowthProjectDto>>();
        await cut.InvokeAsync(list.Instance.LoadMoreAsync);

        cut.WaitForAssertion(() => Assert.HasCount(4, cut.FindAll(".project")));
    }

    /// <summary>A licensed project that shared its options, and one in Trial that didn't.</summary>
    private static GrowthProjectsDto Projects() => new()
    {
        Total = 2,
        Projects =
        [
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Contoso.Shop",
                MadeOn = DateTimeOffset.UtcNow.AddHours(-5),
                Status = GrowthProjectStatus.Licensed,
                TrialEndsOn = DateTimeOffset.UtcNow.AddDays(29),
                LicensedOn = DateTimeOffset.UtcNow.AddHours(-1),
                Teams = ["Growth Labs"],
                Options = new() { ["database"] = "PostgreSQL", ["aspire"] = "True", ["sentry"] = "False", ["module"] = "None" },
                Country = "NL"
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Fabrikam.Crm",
                MadeOn = DateTimeOffset.UtcNow.AddDays(-3),
                Status = GrowthProjectStatus.Trial,
                TrialEndsOn = DateTimeOffset.UtcNow.AddDays(27)
            }
        ]
    };

    /// <summary>Seventeen projects over two months: in the last 30 days 10 Trials ended, 4 of them licensed.</summary>
    private static GrowthDataDto Sample() => new()
    {
        Today = today,
        Days =
        [
            new() { Day = today.AddDays(-50), ProjectsMade = 5, ProjectsLicensed = 1, TeamsLicensed = 1, AccountsCreated = 3 },
            new() { Day = today.AddDays(-20), ProjectsMade = 10, ProjectsLicensed = 4, TeamsLicensed = 3, AccountsCreated = 6, InProduction = 1, TrialsEnded = 6, TrialsEndedLicensed = 2, TrialsConverted = 2 },
            new() { Day = today.AddDays(-5), TrialsEnded = 4, TrialsEndedLicensed = 2, TrialsConverted = 2 },
            new() { Day = today, ProjectsMade = 2, ProjectsLicensed = 1 },
            new() { Day = today.AddDays(10), TrialsEnded = 5, TrialsEndedLicensed = 1 }
        ],
        LicenseDelays = [new() { Day = today.AddDays(-20), Days = 16, Count = 4 }],
        TeamsByProjects = [3, 1, 0, 0],
        TeamProjects = 5,
        PeopleInLicensedTeams = 6
    };

    private async Task<AppTestServer> StartServer(IGrowthController growth)
    {
        var server = new AppTestServer();

        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(growth))).Start(TestContext.CancellationToken);

        return server;
    }

    private static async Task<IRenderedComponent<CascadingValue<Task<AuthenticationState>>>> Render(BunitContext ctx)
    {
        ClaimsPrincipal admin = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Admin"), new Claim(ClaimTypes.Role, AppRoles.GlobalAdmin)], "Test"));

        await ctx.Services.GetRequiredService<IStorageService>().SetItem("access_token", VerifiedAccessToken());

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(PageUrls.Growth);

        return ctx.Render<CascadingValue<Task<AuthenticationState>>>(parameters => parameters
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(admin)))
            .AddChildContent<GrowthPage>());
    }

    /// <summary>What the page looks for before it reads: a session that has lately confirmed it's the user.</summary>
    private static string VerifiedAccessToken()
    {
        static string Encode(string json) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return $$"""{{Encode("{}")}}.{{Encode($$"""{"{{AppClaimTypes.ELEVATED_SESSION}}":"{{DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds()}}"}""")}}.signature""";
    }
}
