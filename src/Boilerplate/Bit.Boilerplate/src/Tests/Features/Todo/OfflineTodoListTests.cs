using System.Diagnostics.Metrics;
using Bunit;
using Bit.Bsync;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;
using Boilerplate.Shared.Features.OfflineSync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Tests.Features.Todo;

/// <summary>The offline to-do list rendered in memory, on the app's own <see cref="OfflineDb"/> and a sync server the test holds.</summary>
[TestClass]
public class OfflineTodoListTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task EditingAnotherItem_Should_SaveTheOneBeingEdited()
    {
        SyncServer server = new("Buy milk", "Call the bank");
        await using var ctx = await SignIn(server);
        var page = Render(ctx);

        await Edit(page, "Buy milk", newTitle: "Buy oat milk");
        await page.InvokeAsync(() => page.Find($"button[aria-label='{AppStrings.Edit}: Call the bank']").ClickAsync(new()));

        Assert.AreEqual("Call the bank", page.Find(".todo-item input:not([type=checkbox])").GetAttribute("value"));
        await server.WaitFor(items => items.Any(item => item.Title is "Buy oat milk"), TestContext.CancellationToken);
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ANewDevice_Should_SayNothingOfNoItemsUntilItsFirstSync()
    {
        SyncServer server = new() { IsHeld = true };
        await using var ctx = await SignIn(server);
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Contains(AppStrings.OfflineTodoSyncing, page.Markup));
        Assert.DoesNotContain(AppStrings.NoTodos, page.Markup);

        server.IsHeld = false;
        page.WaitForAssertion(() => Assert.Contains(AppStrings.NoTodos, page.Markup), TimeSpan.FromSeconds(10));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ADeletionTheServerRefuses_Should_BringTheItemBack()
    {
        SyncServer server = new("Buy milk") { RefusesDeletions = true };
        await using var ctx = await SignIn(server);
        var page = Render(ctx);

        await Click(page, $"button[aria-label='{AppStrings.Delete}: Buy milk']");
        await Click(page, ".app-danger-button");
        await server.WaitForPush(TestContext.CancellationToken);

        page.WaitForAssertion(() =>
        {
            Assert.HasCount(1, page.FindAll(".todo-item"));
            Assert.Contains(AppStrings.OfflineTodoSynced, page.Markup);
        }, TimeSpan.FromSeconds(10));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ARenameOfAnItemDeletedMeanwhile_Should_SaySo()
    {
        SyncServer server = new("Buy milk");
        await using var ctx = await SignIn(server);
        var page = Render(ctx);
        var dialogs = ctx.Render<Bit.BlazorUI.BitModalContainer>();

        await Edit(page, "Buy milk", newTitle: "Buy oat milk");

        var account = await ctx.Services.GetRequiredService<OfflineDb>().Open(TestContext.CancellationToken);
        var id = (await account.GetTodoItems(TestContext.CancellationToken)).Single().Id;
        await page.InvokeAsync(() =>
        {
            Task.Run(() => account.TodoItems.DeleteAsync(id, TestContext.CancellationToken)).GetAwaiter().GetResult(); // The list doesn't render it before this ends.
            return page.Find($"button[title='{AppStrings.Save}']").ClickAsync(new());
        });

        dialogs.WaitForAssertion(() => Assert.Contains(AppStrings.ToDoItemCouldNotBeFound, dialogs.Markup));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ATitleTypedWhileAnotherDeviceRenamesTheItem_Should_BeOneToChoose()
    {
        SyncServer server = new("Buy milk");
        await using var ctx = await SignIn(server);
        var page = Render(ctx);

        await Edit(page, "Buy milk", newTitle: "Buy oat milk");
        server.IsHeld = true;
        await Click(page, $"button[title='{AppStrings.Save}']");
        await server.Rename("Buy milk", "Buy bread");

        await Edit(page, "Buy oat milk", newTitle: "Buy butter");
        server.IsHeld = false;
        page.WaitForAssertion(() => Assert.Contains(AppStrings.OfflineTodoRenamedTwice, page.Markup), TimeSpan.FromSeconds(10));
        await Click(page, $"button[title='{AppStrings.Save}']");

        page.WaitForAssertion(() => Assert.AreSequenceEqual(new[] { "Buy butter", "Buy bread" }, page.FindAll("[role=radiogroup] .app-latin-digits").Select(title => title.TextContent.Trim())));
        Assert.AreEqual("Buy bread", server.Titles.Single());
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ARefusedItem_Should_BeNamedByItsButtons_AndLeaveTheFocusOnThePage()
    {
        SyncServer server = new() { RefusedTitle = "Buy milk" };
        await using var ctx = await SignIn(server);
        var page = Render(ctx);
        var pageReference = page.Find("section").GetAttribute("blazor:elementReference");
        page.WaitForAssertion(() => Assert.Contains(AppStrings.NoTodos, page.Markup));

        await page.InvokeAsync(() => page.Find($"input[placeholder='{AppStrings.TodoAddPlaceholder}']").InputAsync(new() { Value = "Buy milk" }));
        await Click(page, $"button[title='{AppStrings.Add}']");

        Assert.IsNotNull(page.WaitForElement($"button[aria-label='{AppStrings.TryAgain}: Buy milk']", TimeSpan.FromSeconds(10)));
        await Click(page, $"button[aria-label='{AppStrings.Undo}: Buy milk']");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".todo-item")));
        Assert.AreEqual(pageReference, ((ElementReference)ctx.JSInterop.Invocations["Blazor._internal.domWrapper.focus"][^1].Arguments[0]!).Id);
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task AnItemThatNeedsADecision_Should_ComeFirst_OnEveryTab()
    {
        SyncServer server = new("Answer Sara") { RefusedTitle = "Buy milk" };
        await using var ctx = await SignIn(server);
        var page = Render(ctx);
        page.WaitForAssertion(() => Assert.Contains("Answer Sara", page.Find(".todo-item").TextContent));

        await page.InvokeAsync(() => page.Find($"input[placeholder='{AppStrings.TodoAddPlaceholder}']").InputAsync(new() { Value = "Buy milk" }));
        await Click(page, $"button[title='{AppStrings.Add}']");

        page.WaitForAssertion(() => Assert.Contains("Buy milk", page.Find(".todo-item").TextContent), TimeSpan.FromSeconds(10));
        Assert.HasCount(2, page.FindAll(".todo-item"));

        await page.InvokeAsync(() => page.FindAll("[role=tab]").First(tab => tab.TextContent.Contains(AppStrings.Completed)).ClickAsync(new()));
        page.WaitForAssertion(() => Assert.Contains("Buy milk", page.FindAll(".todo-item").Single().TextContent));
    }

    /// <summary>What a page of the collection skips is read again for each page, which adds up with thousands of items.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task EveryItem_Should_BeReadOnce()
    {
        const int count = 1_500;
        SyncServer server = new([.. Enumerable.Range(1, count).Select(number => $"Todo {number}")]);
        await using var ctx = await SignIn(server);
        var account = await ctx.Services.GetRequiredService<OfflineDb>().Open(TestContext.CancellationToken);
        Assert.IsTrue((await account.Sync(TimeSpan.FromSeconds(30), TestContext.CancellationToken)).Reached);

        var materialized = 0L;
        using MeterListener listener = new()
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name is "bsync.query.materialized") listener.EnableMeasurementEvents(instrument);
            }
        };
        AsyncLocal<bool> isMine = new() { Value = true }; // Other tests run beside this one.
        listener.SetMeasurementEventCallback<long>((_, measurement, _, _) => { if (isMine.Value) Interlocked.Add(ref materialized, measurement); });
        listener.SetMeasurementEventCallback<int>((_, measurement, _, _) => { if (isMine.Value) Interlocked.Add(ref materialized, measurement); });
        listener.Start();

        var items = await account.GetTodoItems(TestContext.CancellationToken);

        Assert.HasCount(count, items);
        Assert.AreEqual(count, materialized);

        // The list writes the user's tick into the item it got, before it's saved.
        items[0].Title = "Changed";
        Assert.AreNotEqual("Changed", (await account.TodoItems.GetAsync(items[0].Id, TestContext.CancellationToken))!.Title);
    }

    private static async Task<BunitContext> SignIn(SyncServer server)
    {
        var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => new HttpClient(server) { BaseAddress = new("http://localhost/") }));

        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["nameid"] = Guid.NewGuid(), ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() });
        await ctx.Services.GetRequiredService<IStorageService>().SetItem("access_token", $"e30.{Convert.ToBase64String(claims).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.");

        return ctx;
    }

    private static IRenderedComponent<CascadingAuthenticationState> Render(BunitContext ctx) => ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<OfflineTodoList>());

    // A background refresh renders the list between finding an element and its event, unless both run in one go.
    private static async Task Click(IRenderedComponent<CascadingAuthenticationState> page, string selector)
    {
        page.WaitForElement(selector);
        await page.InvokeAsync(() => page.Find(selector).ClickAsync(new()));
    }

    private static async Task Edit(IRenderedComponent<CascadingAuthenticationState> page, string title, string newTitle)
    {
        await Click(page, $"button[aria-label='{AppStrings.Edit}: {title}']");
        await page.InvokeAsync(() => page.Find(".todo-item input").InputAsync(new() { Value = newTitle }));
    }

    private sealed class SyncServer : HttpMessageHandler
    {
        private static readonly OfflineSyncJsonContext json = OfflineSyncJsonContext.Default;

        private readonly TaskCompletionSource pushed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly BsyncInMemorySyncServer<OfflineTodoItemDto> todoItems;

        public SyncServer(params string[] titles)
        {
            todoItems = new(new BsyncInMemorySyncServerOptions<OfflineTodoItemDto>
            {
                Cloner = BsyncDocumentCloner.Json(json.OfflineTodoItemDto),
                Fingerprint = BsyncDocumentCloner.JsonFingerprint(json.OfflineTodoItemDto),
                Validator = (_, operation, _) => operation.Document.Title == RefusedTitle || (RefusesDeletions && operation.Document.Deleted) ? "refused" : null
            });

            foreach (var title in titles)
            {
                todoItems.PublishAsync(new() { Title = title }, [string.Empty]).GetAwaiter().GetResult();
            }
        }

        public bool IsHeld { get; set; }

        public string? RefusedTitle { get; init; } = "";

        public bool RefusesDeletions { get; init; }

        public IEnumerable<string?> Titles => todoItems.Snapshot().Select(item => item.Title);

        /// <summary>To the page, a change the server publishes is one of another device.</summary>
        public Task Rename(string title, string newTitle) => todoItems.PublishAsync(new() { Id = todoItems.Snapshot().Single(item => item.Title == title).Id, Title = newTitle }, [string.Empty]);

        public Task WaitForPush(CancellationToken cancellationToken) => pushed.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

        public async Task WaitFor(Func<IEnumerable<OfflineTodoItemDto>, bool> condition, CancellationToken cancellationToken)
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(10);

            while (condition(todoItems.Snapshot()) is false)
            {
                Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, $"The server has {string.Join(", ", todoItems.Snapshot().Select(item => $"'{item.Title}'"))}.");
                await Task.Delay(50, cancellationToken);
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            while (IsHeld) await Task.Delay(50, cancellationToken);

            var path = request.RequestUri!.AbsolutePath;

            if (path.EndsWith("/pull", StringComparison.OrdinalIgnoreCase))
                return Answer(JsonContent.Create(todoItems.Pull(await request.Content!.ReadFromJsonAsync(json.BsyncPullRequest, cancellationToken)), json.BsyncPullResultOfflineTodoItemDto));

            if (path.EndsWith("/push", StringComparison.OrdinalIgnoreCase))
            {
                var answer = todoItems.Push((await request.Content!.ReadFromJsonAsync(json.BsyncPushRequestOfflineTodoItemDto, cancellationToken))!);
                pushed.TrySetResult();
                return Answer(JsonContent.Create(answer, json.BsyncPushResultOfflineTodoItemDto));
            }

            return new(HttpStatusCode.NotFound) { RequestMessage = request };

            HttpResponseMessage Answer(HttpContent content) => new(HttpStatusCode.OK) { Content = content, RequestMessage = request };
        }
    }
}
