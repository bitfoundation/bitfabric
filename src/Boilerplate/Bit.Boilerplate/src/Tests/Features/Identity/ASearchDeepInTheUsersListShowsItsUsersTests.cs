namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A search typed while the Users list is scrolled far down shows the users it found, from the first, and clearing a search
/// that found one user loads every row the list shows again.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ASearchDeepInTheUsersListShowsItsUsersTests : AppPageTest
{
    [TestMethod]
    public async Task ASearchDeepInTheUsersListShowsItsUsers()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
                    .Start(cancellationToken);

        var searched = $"Searched {Guid.NewGuid():N}"[..20];
        string[] fullNames = [.. Enumerable.Range(0, 40).Select(_ => $"Listed {Guid.NewGuid():N}"[..20]), .. Enumerable.Range(1, 3).Select(i => $"{searched} {i}")];
        var userIds = await CreateUsers(server, fullNames, cancellationToken);

        try
        {
            await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
            await Page.GoToInApp(PageUrls.Users);

            var searchBox = Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder);
            var list = Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true });
            var rows = list.GetByRole(AriaRole.Option);

            await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "false");

            await searchBox.FillAsync($"{searched} 1");
            await Expect(rows).ToHaveCountAsync(1);

            await searchBox.ClearAsync();

            await Expect(rows.Nth(1)).ToBeVisibleAsync();
            await Expect(list.Locator(".row-placeholder")).ToHaveCountAsync(0);

            await rows.First.FocusAsync();
            await Page.Keyboard.PressAsync("End");
            await Expect(rows.Last).ToHaveAttributeAsync("aria-selected", "true");

            await searchBox.FillAsync(searched);

            await Expect(rows).ToHaveCountAsync(3);
            await Expect(rows.First).ToContainTextAsync($"{searched} 1");
            await Expect(rows.Last).ToContainTextAsync($"{searched} 3");
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private static async Task<Guid[]> CreateUsers(AppTestServer server, string[] fullNames, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var users = fullNames.Select(fullName =>
        {
            var userName = $"listed-{Guid.CreateVersion7():N}";
            var email = $"{userName}@example.com";

            return new User
            {
                Id = Guid.CreateVersion7(),
                FullName = fullName,
                UserName = userName,
                NormalizedUserName = userName.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true,
                CreatedOn = DateTimeOffset.UtcNow
            };
        }).ToArray();

        await dbContext.Users.AddRangeAsync(users, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return [.. users.Select(u => u.Id)];
    }
}
