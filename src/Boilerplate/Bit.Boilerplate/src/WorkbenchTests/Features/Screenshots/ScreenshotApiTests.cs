using System.IO.Compression;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;

namespace Boilerplate.WorkbenchTests.Features.Screenshots;

/// <summary>
/// Screenshots, archives, thumbnails and review sheets come from the headless browser of the Workbench under test, the
/// one a developer or an agent gets them from.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ScreenshotApiTests
{
    public TestContext TestContext { get; set; } = default!;

    private WorkbenchTestServer server = default!;
    private HttpClient client = default!;

    [TestInitialize]
    public async Task Initialize()
    {
        server = await WorkbenchTestsInitializer.SharedServer;
        client = server.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);
    }

    [TestCleanup]
    public void Cleanup() => client.Dispose();

    private static string? MediaType(HttpResponseMessage response) => response.Content.Headers.ContentType?.MediaType;

    private static string? CacheControl(HttpResponseMessage response) => response.Headers.CacheControl?.ToString();

    [TestMethod]
    [DataRow("?device=iphone-se", 750, 1334)]
    [DataRow("?device=iphone-se&rotated=true&theme=dark&data=empty", 1334, 750)]
    [DataRow("?device=store-play-phone&backdrop=ocean&caption=Hello", 1080, 1920)]
    [DataRow("?device=custom&size=640x480", 640, 480)]
    public async Task AScreenshot_Should_HaveTheDevicesPixelSizeAndNoAlphaChannel(string query, int width, int height)
    {
        var response = await client.GetAsync($"api/screenshots/theme{query}", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("image/png", MediaType(response));

        var png = PngInfo.Read(await response.Content.ReadAsByteArrayAsync(TestContext.CancellationToken));

        Assert.AreEqual((width, height), (png.Width, png.Height));
        Assert.IsFalse(png.HasAlpha, "The App Store refuses screenshots with an alpha channel.");
    }

    [TestMethod]
    public async Task AScreenshotOfAPageTheWorkbenchLacks_Should_BeNotFound()
    {
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("api/screenshots/missing", TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("api/checks/missing", TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("api/thumbnails/missing", TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task AnArchive_Should_HoldEveryViewInOrder()
    {
        var url = WorkbenchUrls.ScreenshotArchive(
        [
            ("theme", new WorkbenchScenario { Device = "iphone-se" }, null),
            ("theme", new WorkbenchScenario { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark }, null)
        ]);

        var response = await client.GetAsync(url.TrimStart('/'), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var archive = new ZipArchive(await response.Content.ReadAsStreamAsync(TestContext.CancellationToken));

        Assert.HasCount(2, archive.Entries);
        Assert.Contains("light", archive.Entries[0].FullName);
        Assert.Contains("dark", archive.Entries[1].FullName);
    }

    [TestMethod]
    public async Task AnArchiveThatNamesNoViewTooManyOrAnUnknownPage_Should_BeRefused()
    {
        var tooMany = WorkbenchUrls.ScreenshotArchive(Enumerable.Range(0, 25).Select(_ => ("theme", new WorkbenchScenario(), (string?)null)));
        var unknown = WorkbenchUrls.ScreenshotArchive([("missing", new WorkbenchScenario(), null)]);

        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.GetAsync("api/screenshots/zip", TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.GetAsync("api/screenshots/zip?shots=garbage", TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.GetAsync(tooMany.TrimStart('/'), TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.GetAsync(unknown.TrimStart('/'), TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AThumbnail_Should_BeCapturedOncePerDeviceKindAndRevalidated(bool phone)
    {
        var response = await client.GetAsync($"api/thumbnails/settings?phone={phone}", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("no-cache", CacheControl(response));

        var png = await response.Content.ReadAsByteArrayAsync(TestContext.CancellationToken);
        var info = PngInfo.Read(png);

        Assert.AreEqual(phone, info.Height > info.Width, "A phone's thumbnail stands upright and a desktop's lies on its side.");
        Assert.AreSequenceEqual(png, await client.GetByteArrayAsync($"api/thumbnails/settings?phone={phone}", TestContext.CancellationToken), "The second request gets the same capture.");
    }

    /// <summary>
    /// Behind IIS the headless browser can't send the pairing token with a WebSocket, so it gets a 400 and the circuit
    /// long-polls, which keeps one request open all the time. The wait for an idle network was 8 seconds on every capture.
    /// </summary>
    [TestMethod]
    public async Task ACaptureWhereWebSocketsAreRefused_Should_NotWaitOutTheCircuitsLongPolling()
    {
        await using var refusingServer = await new WorkbenchTestServer().Start(services => services.AddSingleton<IStartupFilter, RefuseWebSockets>());
        using var refusingClient = refusingServer.CreateClient();
        refusingClient.Timeout = TimeSpan.FromMinutes(2);

        // The first one also starts the headless browser.
        Assert.AreEqual(HttpStatusCode.OK, (await refusingClient.GetAsync("api/screenshots/settings?device=iphone-se", TestContext.CancellationToken)).StatusCode);

        var watch = Stopwatch.StartNew();
        var response = await refusingClient.GetAsync("api/screenshots/theme?device=iphone-se", TestContext.CancellationToken);
        watch.Stop();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsLessThan(TimeSpan.FromSeconds(8), watch.Elapsed);
    }

    private sealed class RefuseWebSockets : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Headers.Upgrade.Count > 0)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                await nextMiddleware(context);
            });

            next(app);
        };
    }

    [TestMethod]
    public async Task AReviewSheet_Should_HoldTheViewsAndThePagesComments()
    {
        await using var reviewer = await WorkbenchTestReviewer.Open(server);

        var text = $"Sheet comment {Guid.NewGuid():N}";
        await reviewer.Comment(server, "settings", text);

        var url = WorkbenchUrls.ReviewSheet("settings", [("settings", new WorkbenchScenario { Device = "iphone-se" }, null)], "html");
        var response = await client.GetAsync(url.TrimStart('/'), TestContext.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(text, html);
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains(WorkbenchStrings.SettingsTitle, html);
    }

    [TestMethod]
    public async Task AReviewSheet_Should_AlsoComeAsAPdf()
    {
        var url = WorkbenchUrls.ReviewSheet("theme", [("theme", new WorkbenchScenario { Device = "iphone-se" }, null)], "pdf");
        var response = await client.GetAsync(url.TrimStart('/'), TestContext.CancellationToken);
        var pdf = await response.Content.ReadAsByteArrayAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("application/pdf", MediaType(response));
        Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [TestMethod]
    public async Task AReviewSheetForOtherPagesViews_Should_BeRefused()
    {
        var url = WorkbenchUrls.ReviewSheet("theme", [("settings", new WorkbenchScenario(), null)], "html");

        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.GetAsync(url.TrimStart('/'), TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task ACommentsScreenshot_Should_ShowTheViewItWasLeftOn()
    {
        await using var reviewer = await WorkbenchTestReviewer.Open(server);

        var id = await reviewer.Comment(server, "theme", "Look here", query: "?device=iphone-se&rotated=true");

        var response = await client.GetAsync($"api/review/{id}/screenshot", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var png = PngInfo.Read(await response.Content.ReadAsByteArrayAsync(TestContext.CancellationToken));

        Assert.AreEqual((1334, 750), (png.Width, png.Height));
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("api/review/missing/screenshot", TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task ASnapshot_Should_ChangeWhatTheScreenshotShows()
    {
        var snapshots = server.Services.GetRequiredService<WorkbenchSnapshots>();

        var plain = await client.GetByteArrayAsync("api/screenshots/assistant?device=iphone-se", TestContext.CancellationToken);
        var again = await client.GetByteArrayAsync("api/screenshots/assistant?device=iphone-se", TestContext.CancellationToken);

        Assert.AreSequenceEqual(plain, again, "The same view captures the same image.");

        var store = new AssistantStore();
        new BlexManager().Register(store);
        store.ShowHistory(true);

        var history = snapshots.Add(new JsonObject { [store.Name] = store.SerializeState() }.ToJsonString());
        var shown = await client.GetByteArrayAsync($"api/screenshots/assistant?device=iphone-se&snapshot={history}", TestContext.CancellationToken);

        Assert.AreNotEqual(Convert.ToHexString(plain), Convert.ToHexString(shown), "The snapshot opened the assistant's history.");
    }

    [TestMethod]
    public async Task AScreenshot_Should_LoadOnlyTheAddressesThePagesNeed()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var asked = listener.AcceptTcpClientAsync(TestContext.CancellationToken).AsTask();

        var reply = new BitAiMessage(BitAiRole.Assistant);
        reply.AddPart(new BitAiTextPart($"![A picture](http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/picture.png)"));
        var conversation = new BitAiConversation();
        conversation.AddMessage(reply);

        var store = new AssistantStore();
        new BlexManager().Register(store);
        store.Keep(new(conversation.ConversationId, BitAiConversationSerializer.ToJson(conversation)));
        store.Open(conversation.ConversationId);

        var chat = server.Services.GetRequiredService<WorkbenchSnapshots>().Add(new JsonObject { [store.Name] = store.SerializeState() }.ToJsonString());
        await client.GetByteArrayAsync($"api/screenshots/assistant?device=iphone-se&snapshot={chat}", TestContext.CancellationToken);

        Assert.IsFalse(asked.IsCompleted, "The picture loaded an address of another server.");
    }
}
