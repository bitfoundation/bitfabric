using Bit.Bsync;
using Microsoft.AspNetCore.Identity;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Todo;

/// <summary>What the offline todo page's tests share: a user of their own, and what the server has of the user's items.</summary>
public abstract class OfflineTodoSyncTestsBase : AppTestBase
{
    protected const string Password = "12345678";

    protected async Task AddTodoItem(IPage page, string title)
    {
        await page.GetByPlaceholder(AppStrings.TodoAddPlaceholder).FillEnsuringStable(title);
        // Disabled until the debounced binding has the title; ClickAsync waits for it to be enabled.
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Add, Exact = true }).ClickAsync();

        await Expect(page.GetByText(title)).ToBeVisibleAsync();
    }

    protected async Task AddPhoto(IPage page, string title)
    {
        await PickPhoto(page, TodoItem(page, title).GetByRole(AriaRole.Button, new() { Name = AppStrings.OfflineTodoAddPhotos }));

        await Expect(TodoItem(page, title).Locator(".todo-photos img")).ToBeVisibleAsync();
    }

    /// <summary>Clicks <paramref name="addPhotos"/> and answers the file picker it opens with one photo.</summary>
    protected abstract Task PickPhoto(IPage page, ILocator addPhotos);

    protected static ILocator TodoItem(IPage page, string title) => page.Locator(".todo-item", new() { HasText = title });

    /// <returns>How many photos the item has on the server, null when it isn't there.</returns>
    protected async Task<int?> PhotosOnTheServer(AppDbContext dbContext, Guid userId, string title)
    {
        return await dbContext.TodoItems.IgnoreQueryFilters()
            .Where(todoItem => todoItem.UserId == userId && todoItem.Title == title)
            .Select(todoItem => (int?)todoItem.Photos.Count)
            .FirstOrDefaultAsync(TestContext.CancellationToken);
    }

    protected async Task WaitForThePhotoOnTheServer(AppDbContext dbContext, Guid userId, string title, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        int? photos;

        while ((photos = await PhotosOnTheServer(dbContext, userId, title)) is not 1 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        }

        Assert.AreEqual(1, photos, $"The item added while offline didn't reach the server's database with its photo within {timeout}.");
    }

    /// <summary>
    /// A confirmed user in the store's members user-group, which carries Todo_Manage_Self. A user of the test's own: willow-user
    /// is signed in by other tests too, and the todo page needs a privileged session, which a user holding three already
    /// cannot get.
    /// </summary>
    protected async Task<Guid> CreateTodoUser(AppDbContext dbContext, string email)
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
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);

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
        await db.Set<BsyncDocumentAccessRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(CancellationToken.None);
        await db.Set<BsyncHeadSampleRow>().Where(row => feeds.Any(feed => feed.FeedId == row.FeedId)).ExecuteDeleteAsync(CancellationToken.None);
        await feeds.ExecuteDeleteAsync(CancellationToken.None);
        await db.TodoItems.IgnoreQueryFilters().Where(todoItem => todoItem.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        // The demo's own OfflineSyncRetentionJobRunner deletes the photo's file, which no row names any more.
        await db.SyncedFiles.Where(file => file.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.UserSessions.IgnoreQueryFilters().Where(session => session.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.UserRoles.IgnoreQueryFilters().Where(userRole => userRole.UserId == userId).ExecuteDeleteAsync(CancellationToken.None);
        await db.Users.IgnoreQueryFilters().Where(user => user.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
    }
}
