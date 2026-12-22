namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>The showcases' sample data has to follow the page switches, so a designer sees the page with few, many or long items.</summary>
[TestClass, TestCategory("UnitTest")]
public class ShowcaseDataTests
{
    private static readonly ServiceProvider services = WorkbenchTestServer.CreateBuilder().Services.BuildServiceProvider();

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheBuildings_Should_FollowTheAmountAndNamesSwitches()
    {
        var normal = await GetBuildings(new());
        var few = await GetBuildings(new WorkbenchScenario().WithSwitch("amount", "few"));
        var many = await GetBuildings(new WorkbenchScenario().WithSwitch("amount", "many"));

        Assert.IsNotEmpty(few);
        Assert.IsLessThan(normal.Count, few.Count);
        Assert.IsGreaterThan(normal.Count, many.Count);
        Assert.AreAllDistinct(many.Select(b => b.Id).ToArray());
        Assert.IsTrue(many.All(b => NetherlandsBoundary.Contains(b.Latitude, b.Longitude)), "Every copy still sits inside the country.");

        var longNames = await GetBuildings(new WorkbenchScenario().WithSwitch("names", "long"));

        Assert.IsGreaterThan(normal.Max(b => b.Name.Length), longNames.Min(b => b.Name.Length));
    }

    private async Task<List<Building>> GetBuildings(WorkbenchScenario scenario)
    {
        await using var scope = services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<WorkbenchScenarioState>().Set(scenario);

        return await scope.ServiceProvider.GetRequiredService<BuildingsService>().GetAll(TestContext.CancellationToken);
    }
}
