using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Tests.Features.Todo;

/// <summary>
/// The offline to-do page in Blazor WebAssembly mode, the only one of the web app's modes that works without internet, and
/// in Blazor Server mode, which development runs in.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class OfflineTodoSyncTests : AppPageTest
{
    [TestMethod]
    public async Task WhatIsAddedAndChangedOffline_Should_ReachTheServer()
    {
        var run = Guid.NewGuid().ToString("N");
        var onlineTitle = $"Online {run}";
        var offlineTitle = $"Offline {run}";

        await using var server = new AppTestServer(Context);

        await OpenOfflineTodoPage(server, BlazorWebAppMode.BlazorWebAssembly);
        await SearchTodoItems(run);

        // The first photo downloads the image editor, which only a published app has on the device beforehand.
        await AddTodoItem(onlineTitle);
        await AddPhoto(onlineTitle, TestImageFactory.Red);
        await WaitForTodoItemOnServer(server, onlineTitle, photosCount: 1);

        await Context.SetOfflineAsync(offline: true);
        await AddTodoItem(offlineTitle);
        await AddPhoto(offlineTitle, TestImageFactory.Green);
        await Expect(Page.GetByText(AppStrings.OfflineTodoOffline)).ToBeVisibleAsync();
        Assert.IsNull(await FindTodoItemOnServer(server, offlineTitle));

        // Loading the page again reads the item and its photo back from the device.
        await Context.SetOfflineAsync(offline: false);
        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await SearchTodoItems(run);
        await Expect(TodoItem(offlineTitle).Locator(".todo-photos img")).ToBeVisibleAsync();
        await WaitForTodoItemOnServer(server, offlineTitle, photosCount: 1);

        // Renamed here while offline and on another device meanwhile: the page asks which title to keep.
        var titleHere = $"Renamed here {run}";
        var titleThere = $"Renamed elsewhere {run}";

        await Context.SetOfflineAsync(offline: true);
        await TodoItem(offlineTitle).GetByRole(AriaRole.Button, new() { Name = AppStrings.Edit }).ClickAsync();
        var saveButton = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true });
        await Page.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.Title }).FillEnsuringStable(titleHere, until: () => saveButton.IsEnabledAsync());
        await saveButton.ClickAsync();
        await Expect(TodoItem(titleHere)).ToBeVisibleAsync();

        await RenameElsewhere(server, offlineTitle, titleThere);
        await Context.SetOfflineAsync(offline: false);

        await TodoItem(titleHere).GetByRole(AriaRole.Button, new() { Name = AppStrings.OfflineTodoChooseTitle }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.OfflineTodoConflictHint)).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Radio, new() { Name = titleThere })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Dialog).GetByText(titleHere).ClickAsync();
        await saveButton.ClickAsync();

        await WaitForTodoItemOnServer(server, titleHere, photosCount: 1);
        await Expect(Page.GetByText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task APhotoAddedOnBlazorServer_Should_ReachTheServer()
    {
        var run = Guid.NewGuid().ToString("N");
        var title = $"Photo {run}";

        await using var server = new AppTestServer(Context);

        await OpenOfflineTodoPage(server, BlazorWebAppMode.BlazorServer);
        await SearchTodoItems(run);

        await AddTodoItem(title);
        await AddPhoto(title, TestImageFactory.Red);
        await WaitForTodoItemOnServer(server, title, photosCount: 1);
    }

    private async Task OpenOfflineTodoPage(AppTestServer server, BlazorWebAppMode blazorMode)
    {
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = blazorMode.ToString())
            .Start(TestContext.CancellationToken);

        // The seeded global admin, since a new user of a multi-tenant app belongs to no tenant and has no to-do feature.
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.OfflineTodo).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page).ToHaveTitleAsync(AppStrings.OfflineTodoTitle);
        await Expect(Page.GetByPlaceholder(AppStrings.TodoAddPlaceholder)).ToBeVisibleAsync();

        // The field being on screen is not the app being ready for it, and the first thing this page is asked to do
        // happens while the browser is offline - where a value dropped by hydration cannot be diagnosed from the result.
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator(".todo-list")).ToBeVisibleAsync();
    }

    /// <summary>The list renders only the items that fit on the screen, and earlier runs left theirs in it.</summary>
    private Task SearchTodoItems(string text) => Page.GetByPlaceholder(AppStrings.TodoSearchPlaceholder).FillEnsuringStable(text);

    private async Task AddTodoItem(string title)
    {
        // The Add button is disabled until the debounced title binding kicks in, which makes it the proof that the app -
        // and not merely the pre-rendered input - received the title: on the first add, the page can still be the
        // pre-rendered one, whose fields are markup nobody is listening to.
        var addButton = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Add, Exact = true });

        await Page.GetByPlaceholder(AppStrings.TodoAddPlaceholder)
                  .FillEnsuringStable(title, until: () => addButton.IsEnabledAsync());

        await addButton.ClickAsync();

        await Expect(Page.GetByText(title)).ToBeVisibleAsync();
    }

    private async Task AddPhoto(string title, Bit.Bmage.BmageRgba32 color)
    {
        var fileChooser = await Page.RunAndWaitForFileChooserAsync(() => TodoItem(title).GetByRole(AriaRole.Button, new() { Name = AppStrings.OfflineTodoAddPhotos }).ClickAsync());

        // A bitmap, to be as big as a photo: a small file crosses a circuit in one go, which hides a read that never ends.
        await fileChooser.SetFilesAsync(new FilePayload { Name = "photo.bmp", MimeType = "image/bmp", Buffer = TestImageFactory.Solid(color, 800, 600, Bit.Bmage.BmageImageFormat.Bmp) });

        await Expect(TodoItem(title).Locator(".todo-photos img")).ToBeVisibleAsync();
    }

    private ILocator TodoItem(string title) => Page.Locator(".todo-item", new() { HasText = title });

    /// <summary>To the page, a change the server publishes is one of another device.</summary>
    private async Task RenameElsewhere(AppTestServer server, string title, string newTitle)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var item = await dbContext.TodoItems.IgnoreQueryFilters().Include(item => item.Photos).SingleAsync(item => item.Title == title, TestContext.CancellationToken);
        item.Title = newTitle;
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        await ((IBsyncPublisher<OfflineTodoItemDto>)scope.ServiceProvider.GetRequiredService<IBsyncAuthority<OfflineTodoItemDto>>()).UpsertAsync(item.UserId.ToString(), new()
        {
            Id = item.Id,
            Title = item.Title,
            IsDone = item.IsDone,
            Photos = [.. item.Photos.Select(photo => new BsyncBlobReference(photo.Id, photo.Sha256, photo.Size, photo.ContentType, photo.FileName))]
        }, cancellationToken: TestContext.CancellationToken);
    }

    private async Task WaitForTodoItemOnServer(AppTestServer server, string title, int photosCount)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (await FindTodoItemOnServer(server, title) != photosCount)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail($"'{title}' didn't reach the server with its {photosCount} photo(s).");

            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.CancellationToken);
        }
    }

    /// <returns>How many photos the item has on the server, null when it isn't there.</returns>
    private async Task<int?> FindTodoItemOnServer(AppTestServer server, string title)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TodoItems.IgnoreQueryFilters()
            .Where(item => item.Title == title)
            .Select(item => (int?)item.Photos.Count)
            .FirstOrDefaultAsync(TestContext.CancellationToken);
    }
}
