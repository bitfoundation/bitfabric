using Bit.Bsync;
using Microsoft.AspNetCore.Identity;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Todo;

/// <summary>
/// <c>OfflineTodoSyncTests</c>' scenario (Boilerplate.Tests) on the real thing: the offline todo demo is Blazor WebAssembly
/// standalone, trimmed, on another origin than its api and in bswup's full offline mode - none of which a test server running
/// the source tree exercises. A todo item and its photo added while offline have to live in the browser until the app is back
/// online, and then reach the server by themselves.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebOfflineTodoSyncTests : AppTestBase
{
    private const string password = "12345678";

    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// A user of its own: store-user is signed in by other tests too, and the todo page needs a privileged session,
    /// which a user holding three already cannot get.
    /// </summary>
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

        await SignIn(page, email, password);
        await page.GoToInApp(PageUrls.OfflineTodo);

        await Expect(page).ToHaveTitleAsync(AppStrings.OfflineTodoTitle);
        await Expect(page.GetByPlaceholder(AppStrings.TodoAddPlaceholder)).ToBeVisibleAsync();
        // Full offline mode: every asset has to be in the service worker's cache before the network goes away.
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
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

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(60);
        int? photos;

        while ((photos = await PhotosOnTheServer(dbContext, userId, offlineTitle)) is not 1 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        }

        Assert.AreEqual(1, photos, "The item added while offline never reached the server's database with its photo.");
        await Expect(page.GetByText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    private async Task AddTodoItem(IPage page, string title)
    {
        await page.GetByPlaceholder(AppStrings.TodoAddPlaceholder).FillEnsuringStable(title);
        // Disabled until the debounced binding has the title; ClickAsync waits for it to be enabled.
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Add, Exact = true }).ClickAsync();

        await Expect(page.GetByText(title)).ToBeVisibleAsync();
    }

    private async Task AddPhoto(IPage page, string title)
    {
        var fileChooser = await page.RunAndWaitForFileChooserAsync(() => TodoItem(page, title).GetByRole(AriaRole.Button, new() { Name = AppStrings.OfflineTodoAddPhotos }).ClickAsync());

        await fileChooser.SetFilesAsync(new FilePayload { Name = "photo.png", MimeType = "image/png", Buffer = TestImages.ProfileImagePng() });

        await Expect(TodoItem(page, title).Locator(".todo-photos img")).ToBeVisibleAsync();
    }

    private static ILocator TodoItem(IPage page, string title) => page.Locator(".todo-item", new() { HasText = title });

    /// <returns>How many photos the item has on the server, null when it isn't there.</returns>
    private async Task<int?> PhotosOnTheServer(AppDbContext dbContext, Guid userId, string title)
    {
        return await dbContext.TodoItems.IgnoreQueryFilters()
            .Where(todoItem => todoItem.UserId == userId && todoItem.Title == title)
            .Select(todoItem => (int?)todoItem.Photos.Count)
            .FirstOrDefaultAsync(TestContext.CancellationToken);
    }

    /// <summary>A confirmed user in the store's members user-group, which carries Todo_Manage_Self.</summary>
    private async Task<Guid> CreateTodoUser(AppDbContext dbContext, string email)
    {
        var membersRoleId = await dbContext.Roles.IgnoreQueryFilters()
            .Where(role => role.Name == AppRoles.Members && role.TenantId == TenantConfiguration.FallbackTenantId)
            .Select(role => role.Id)
            .SingleAsync(TestContext.CancellationToken);

        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email.Split('@')[0],
            NormalizedUserName = email.Split('@')[0].ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedOn = DateTimeOffset.UtcNow
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);

        // Registered before the write, so a half-made user is taken down too.
        RegisterForCleanup(() => DeleteUser(user.Id));

        await dbContext.Users.AddAsync(user, TestContext.CancellationToken);
        await dbContext.UserRoles.AddAsync(new UserRole { UserId = user.Id, RoleId = membersRoleId, TenantId = TenantConfiguration.FallbackTenantId }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return user.Id;
    }

    /// <summary>Not on the test's token: a canceled or timed out test still owes the deployment its cleanup.</summary>
    private static async Task DeleteUser(Guid userId)
    {
        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(CancellationToken.None);
        await using var db = await globalApiClient.DbContextFactory!.CreateDbContextAsync(CancellationToken.None);

        var scope = userId.ToString();
        var feeds = db.Set<BsyncFeedRow>().Where(feed => feed.Scope == scope);

        await db.Set<BsyncDocumentRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(CancellationToken.None);
        await db.Set<BsyncReceiptRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(CancellationToken.None);
        await feeds.ExecuteDeleteAsync(CancellationToken.None);
        await db.TodoItems.IgnoreQueryFilters().Where(todoItem => todoItem.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        // The demo's own OfflineSyncRetentionJobRunner deletes the photo's file, which no row names any more.
        await db.SyncedFiles.Where(file => file.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.UserSessions.IgnoreQueryFilters().Where(session => session.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.UserRoles.IgnoreQueryFilters().Where(userRole => userRole.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.Users.IgnoreQueryFilters().Where(user => user.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
    }
}
