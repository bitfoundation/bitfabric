using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Todo;

/// <summary>
/// <c>OfflineTodoSyncTests</c>' scenario (Boilerplate.Tests) on the real thing: the offline todo demo is Blazor WebAssembly
/// standalone, trimmed, on another origin than its api and in bswup's full offline mode - none of which a test server running
/// the source tree exercises. A todo item and its photo added while offline have to live in the browser until the app is back
/// online, and then reach the server by themselves.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebOfflineTodoSyncTests : OfflineTodoSyncTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task ATodoItemAndItsPhotoAddedOffline_Should_ReachTheServer_OnceTheAppIsBackOnline()
    {
        await SkipWithoutGlobalAdminCredentials();

        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        var marker = Guid.NewGuid().ToString("N")[..10];
        var email = $"e2e-{marker}@bitfabric.co";
        var offlineTitle = $"added offline {marker}";

        var userId = await CreateTodoUser(dbContext, email);

        var page = await OpenApp(App.TodoOffline);
        await WaitUntilInteractive(page);

        await SignIn(page, email, Password);
        // Not GoToInApp: it waits for a quiet network, and a signed-in user's sync keeps a request open.
        await page.GotoAsync(new Uri(new Uri(page.Url), PageUrls.OfflineTodo).ToString());
        await WaitUntilInteractive(page);

        await Expect(page).ToHaveTitleAsync(AppStrings.OfflineTodoTitle);
        await Expect(page.GetByPlaceholder(AppStrings.TodoAddPlaceholder)).ToBeVisibleAsync();
        await Expect(page.Locator(".todo-list")).ToBeVisibleAsync();

        // ---- Offline: the item and its photo live only in the browser, and are still there once the app starts again ----
        await Context.SetOfflineAsync(offline: true);
        await AddTodoItem(page, offlineTitle);
        await AddPhoto(page, offlineTitle);
        await page.ReloadAsync();
        await Expect(TodoItem(page, offlineTitle).Locator(".todo-photos img")).ToBeVisibleAsync();

        Assert.IsNull(await PhotosOnTheServer(dbContext, userId, offlineTitle),
            "The item added while offline is already on the server, so nothing was ever offline.");

        // ---- Back online: what waits is sent without the user doing anything ----
        await Context.SetOfflineAsync(offline: false);

        await WaitForThePhotoOnTheServer(dbContext, userId, offlineTitle, TimeSpan.FromSeconds(60));
        await Expect(page.GetByText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    protected override async Task PickPhoto(IPage page, ILocator addPhotos)
    {
        var fileChooser = await page.RunAndWaitForFileChooserAsync(() => addPhotos.ClickAsync());

        await fileChooser.SetFilesAsync(new FilePayload { Name = "photo.png", MimeType = "image/png", Buffer = TestImages.ProfileImagePng() });
    }
}
