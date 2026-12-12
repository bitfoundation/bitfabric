namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The names in the Users and User groups lists keep their own reading order, yet line up on the page's edge. They were
/// lined up by <c>text-align: match-parent</c>, which Chromium doesn't support, so in a right-to-left language an English
/// name sat on the left while the Persian names sat on the right.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class NamesInTheManagementListsTests : AppPageTest
{
    [TestMethod]
    public async Task AnEnglishName_Should_LineUpOnTheRight_InARightToLeftLanguage()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app runs in one language only.");
        }

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
                    .Start(cancellationToken);

        var persian = CultureInfo.GetCultureInfo("fa-IR");
        string InPersian(string key) => AppStrings.ResourceManager.GetString(key, persian)!;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var fullName = $"Ellen {suffix}";
        var email = $"ellen-{suffix}@example.com";
        var userId = await CreateUser(server, fullName, email, cancellationToken);

        try
        {
            await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
            // Loaded rather than navigated to in the app, which keeps the language it runs in.
            await Page.GotoAsync(new Uri(server.WebAppAddress, $"/{persian.Name}{PageUrls.Users}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Page.WaitForBlazorInteractive();
            await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");

            await Page.GetByPlaceholder(InPersian(nameof(AppStrings.SearchUsersPlaceholder))).FillAsync(fullName);
            var users = Page.GetByRole(AriaRole.Listbox, new() { Name = InPersian(nameof(AppStrings.Users)), Exact = true }).GetByRole(AriaRole.Option);
            await Expect(users).ToHaveCountAsync(1);

            await ExpectOnTheRightEdge(users.GetByText(fullName, new() { Exact = true }));
            await ExpectOnTheRightEdge(users.GetByText(email, new() { Exact = true }));

            await Page.GoToInApp(PageUrls.Roles, persian.Name);

            await Page.GetByPlaceholder(InPersian(nameof(AppStrings.SearchRolesPlaceholder))).FillAsync(AppRoles.GlobalAdmin);
            var roles = Page.GetByRole(AriaRole.Listbox, new() { Name = InPersian(nameof(AppStrings.UserGroups)), Exact = true }).GetByRole(AriaRole.Option);

            await ExpectOnTheRightEdge(roles.GetByText(AppRoles.GlobalAdmin, new() { Exact = true }));
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => u.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private async Task ExpectOnTheRightEdge(ILocator text)
    {
        await Expect(text).ToBeVisibleAsync();

        // Measured on the words themselves: their box always spans the row, wherever they sit in it.
        var gap = await text.EvaluateAsync<double>("""
            element => {
                const words = document.createRange();
                words.selectNodeContents(element);
                return element.getBoundingClientRect().right - parseFloat(getComputedStyle(element).paddingRight) - words.getBoundingClientRect().right;
            }
            """);

        Assert.AreEqual(0, gap, 1, $"\"{await text.TextContentAsync()}\" ends {gap:0}px short of the right edge of its row.");
    }

    private static async Task<Guid> CreateUser(AppTestServer server, string fullName, string email, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = fullName,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            CreatedOn = DateTimeOffset.UtcNow
        };

        await dbContext.Users.AddAsync(user, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return user.Id;
    }
}
