namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// On Blazor Server, Ctrl+F focuses the Users list's search box, the arrow keys, Home and End move through its rows and
/// Enter opens the one they reached. A search typed while the list is scrolled far down shows the users it found, from the first, and clearing a search that found one
/// user loads every row the list shows again.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheUsersListAnswersItsSearchAndKeysTests : AppPageTest
{
    [TestMethod]
    public async Task TheUsersListAnswersItsSearchAndKeys()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
                    .Start(cancellationToken);

        // Other tests add users to the same database meanwhile, so the rows are searched down to users only this test has.
        var searched = $"Searched {Guid.NewGuid():N}"[..20];
        string[] fullNames = [.. Enumerable.Range(0, 40).Select(_ => $"Listed {Guid.NewGuid():N}"[..20]), .. Enumerable.Range(1, 3).Select(i => $"{searched} {i}")];
        var userIds = await CreateUsers(server, fullNames, cancellationToken);
        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);

        try
        {
            await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);
            await Page.GoToInApp(PageUrls.Users);

            var searchBox = Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder);
            var list = Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true });
            var rows = list.GetByRole(AriaRole.Option);

            await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "false");
            await Expect(searchBox).Not.ToBeFocusedAsync();

            await Page.Keyboard.PressAsync("Control+F");

            await Expect(searchBox).ToBeFocusedAsync();

            await searchBox.FillAsync($"{searched} 1");
            await Expect(rows).ToHaveCountAsync(1);

            await searchBox.ClearAsync();

            await Expect(rows.Nth(1)).ToBeVisibleAsync();
            await Expect(list.Locator(".row-placeholder")).ToHaveCountAsync(0);

            await rows.First.FocusAsync();
            await Page.Keyboard.PressAsync("End");
            // Not rows.Last: a user another test adds meanwhile is a row after the one that has the focus.
            await Expect(list.Locator("[role=option]:focus")).Not.ToHaveAttributeAsync("aria-posinset", "1");

            await searchBox.FillAsync(searched);

            await Expect(rows).ToHaveCountAsync(3);
            await Expect(rows.First).ToContainTextAsync($"{searched} 1");
            await Expect(rows.Last).ToContainTextAsync($"{searched} 3");

            await rows.First.FocusAsync();
            await Page.Keyboard.PressAsync("ArrowDown");

            await Expect(rows.Nth(1)).ToBeFocusedAsync();
            await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "false");

            await Page.Keyboard.PressAsync("Enter");

            await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");

            await rows.Nth(1).FocusAsync();
            await Page.Keyboard.PressAsync("Home");

            await Expect(rows.First).ToBeFocusedAsync();

            await Page.Keyboard.PressAsync("End");

            await Expect(rows.Last).ToBeFocusedAsync();
            await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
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
