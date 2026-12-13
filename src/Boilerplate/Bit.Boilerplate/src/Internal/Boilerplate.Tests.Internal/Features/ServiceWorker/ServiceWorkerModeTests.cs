namespace Boilerplate.Tests.Internal.Features.ServiceWorker;

/// <summary>
/// Each demo shows one of bit Bswup's modes, and the Blazor modes board links each mode to its demo. A project made with
/// the offline database ships in FullOffline, which TodoOffline runs as bit new makes it, and AdminPanel runs the
/// NoPrerender every other project ships with. Todo is made with the offline database too and switches to
/// InitialPrerender, and Sales to AlwaysPrerender, with a line cd-demo-*.yml adds after the template's.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class ServiceWorkerModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(App.TodoOffline, "FullOffline", DisplayName = nameof(App.TodoOffline))]
    [DataRow(App.AdminPanel, "NoPrerender", DisplayName = nameof(App.AdminPanel))]
    [DataRow(App.Todo, "InitialPrerender", DisplayName = nameof(App.Todo))]
    [DataRow(App.Sales, "AlwaysPrerender", DisplayName = nameof(App.Sales))]
    public async Task ServiceWorker_Should_RunTheModeItsDemoShows(App app, string mode)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

        var worker = await httpClient.GetStringAsync(new Uri(new Uri(DeployedApps.AddressOf(app)), "service-worker.js"), TestContext.CancellationToken);

        // bit Bswup reads self.mode once the file has run, so the last assignment is the one it gets.
        var assigned = ModeAssignment().Matches(worker).Select(match => match.Groups["mode"].Value).LastOrDefault();

        Assert.AreEqual(mode, assigned, $"{DeployedApps.AddressOf(app)}service-worker.js runs {assigned ?? "no mode"}.");
    }

    [GeneratedRegex(@"^\s*self\.mode\s*=\s*'(?<mode>\w+)'", RegexOptions.Multiline)]
    private static partial Regex ModeAssignment();
}
