namespace Bit.Fabric.WorkbenchTests.Features.Catalog;

/// <summary>
/// What bit CLI reads to list a Workbench's boards and pages on bit's VS Code extension: every board of the catalog with its
/// latest version and every page with its review status, in the language the request asks for.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class CatalogApiTests
{
    public TestContext TestContext { get; set; } = default!;

    private static string Text(string key, CultureInfo culture) => WorkbenchStrings.ResourceManager.GetString(key, culture) ?? key;

    private async Task<JsonArray> Read(HttpClient client, string url, string? language = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        using var response = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken))!.AsArray();
    }

    [TestMethod]
    public async Task TheBoards_Should_BeListedAsTheCatalogHasThem()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        var boards = await Read(client, "api/boards");
        var english = CultureInfoManager.DefaultCulture;

        Assert.AreSequenceEqual(WorkbenchBoardCatalog.Groups.SelectMany(group => group.Boards).Select(board => board.Id).ToArray(), boards.Select(board => (string)board!["id"]!).ToArray(), "In their groups, as /boards lists them.");

        foreach (var board in WorkbenchBoardCatalog.Boards)
        {
            var listed = boards.Single(b => (string?)b!["id"] == board.Id)!;
            var version = board.Version!;

            Assert.AreEqual($"/boards/{board.Id}", (string?)listed["page"]);
            Assert.AreEqual(Text(board.TitleKey, english), (string?)listed["title"]);
            Assert.AreEqual(Text(board.SummaryKey, english), (string?)listed["summary"]);
            Assert.AreEqual(board.Kind.ToString().ToLowerInvariant(), (string?)listed["kind"]);
            Assert.AreEqual(Text(WorkbenchBoardCatalog.TitleKeyOf(board.Kind), english), (string?)listed["group"]);
            Assert.AreEqual(board.IconName, (string?)listed["iconName"]);
            Assert.AreEqual(board.Updated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), (string?)listed["date"]);
            Assert.AreEqual(version.Number, (int)listed["version"]!["number"]!);
            Assert.AreEqual(version.At.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture), (string?)listed["version"]!["at"]);
            Assert.AreEqual(Text(version.NoteKey, english), (string?)listed["version"]!["note"]);
        }
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task TheBoards_Should_SpeakTheRequestsLanguage()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        using var client = server.CreateClient();

        var boards = await Read(client, "api/boards", "fa-IR");
        var persian = CultureInfo.GetCultureInfo("fa-IR");
        var deployments = boards.Single(b => (string?)b!["id"] == "deployments")!;

        Assert.AreEqual(Text(nameof(WorkbenchStrings.DeploymentsBoardTitle), persian), (string?)deployments["title"]);
        Assert.AreNotEqual(WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.DeploymentsBoardTitle), CultureInfoManager.DefaultCulture), (string?)deployments["title"]);
        Assert.AreEqual(Text(nameof(WorkbenchStrings.DeploymentsBoardSummary), persian), (string?)deployments["summary"]);
        Assert.AreEqual(Text(WorkbenchBoardCatalog.Find("deployments")!.Version!.NoteKey, persian), (string?)deployments["version"]!["note"]);
    }

    [TestMethod]
    public async Task ThePages_Should_BeListedWithTheReviewStatusEachHas()
    {
        // A review of its own, so no other test's statuses show.
        await using var server = await new WorkbenchTestServer().Start(cancellationToken: TestContext.CancellationToken);
        using var client = server.CreateClient();

        var pages = await Read(client, "api/pages");
        var english = CultureInfoManager.DefaultCulture;

        Assert.AreSequenceEqual(WorkbenchPageCatalog.Pages.Select(page => page.Key).ToArray(), pages.Select(page => (string)page!["key"]!).ToArray());

        foreach (var page in WorkbenchPageCatalog.Pages)
        {
            var listed = pages.Single(p => (string?)p!["key"] == page.Key)!.AsObject();

            Assert.AreEqual($"/pages/{page.Key}", (string?)listed["page"]);
            Assert.AreEqual(Text(page.TitleKey, english), (string?)listed["title"]);
            Assert.AreEqual(Text(page.CategoryKey, english), (string?)listed["group"]);
            Assert.IsTrue(listed.ContainsKey("status"));
            Assert.IsNull(listed["status"], "A page nobody has set a status on has none.");
        }

        (await client.PostAsJsonAsync("api/review/pages/theme/status", new { status = "inreview", agent = "Claude Code" }, TestContext.CancellationToken)).EnsureSuccessStatusCode();

        pages = await Read(client, "api/pages");

        Assert.AreEqual("inreview", (string?)pages.Single(p => (string?)p!["key"] == "theme")!["status"]);
        Assert.HasCount(1, pages.Where(p => p!["status"] is not null));
    }
}
