namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The open user and the open user group are in their page's address: a link opens them, a user's groups link to theirs,
/// and Back closes the one opened from the list.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class UsersAndUserGroupsOpenFromTheirAddressTests : AppPageTest
{
    [TestMethod]
    public async Task UsersAndUserGroupsOpenFromTheirAddress()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);
        var group = await CreateGroupOf(server, user.Id, cancellationToken);

        try
        {
            // A mailed code gives the step-up too, so the pages ask for none.
            await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);

            var opened = Page.Locator(".details-persona");

            await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Users}?id={user.Id}").ToString());
            await Expect(Page.GetByText(user.Id.ToString())).ToBeVisibleAsync();

            await Page.GetByRole(AriaRole.Link, new() { Name = group.Name!, Exact = true }).ClickAsync();
            await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Roles}\\?id={group.Id}$"));
            await Expect(opened).ToContainTextAsync(group.Name!);

            await Page.GoBackAsync();
            await Expect(Page.GetByText(user.Id.ToString())).ToBeVisibleAsync();

            await Page.GoToInApp(PageUrls.Users);
            await Expect(opened).ToHaveCountAsync(0);

            await Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder).FillEnsuringStable(user.Email);
            await Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true }).GetByRole(AriaRole.Option).Filter(new() { HasText = user.Email }).ClickAsync();
            await Expect(opened).ToBeVisibleAsync();
            await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Users}\\?id={user.Id}$"));

            await Page.GoBackAsync();
            await Expect(opened).ToHaveCountAsync(0);
            await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Users}$"));
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles.Where(role => role.Id == group.Id).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private static async Task<Role> CreateGroupOf(AppTestServer server, Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"linked-{Guid.NewGuid():N}";
        var group = new Role { Id = Guid.CreateVersion7(), Name = name, NormalizedName = name.ToUpperInvariant(), Users = [new() { UserId = userId }] };

        await dbContext.Roles.AddAsync(group, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return group;
    }
}
