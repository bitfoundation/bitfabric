namespace Bit.Fabric.Tests.Features.Culture;

/// <summary>
/// An email, a user name or another name a user typed reads in Persian the way it was typed. Persian draws 0 to 9 from a
/// face of Persian digits first in its fonts (See _rtl-fonts.scss), so an email that didn't opt out of it showed
/// user۳۴@example.com; the account menu cut an English name at its start, the end of a right-to-left line; and the Users and
/// User groups lists, lined up by <c>text-align: match-parent</c>, which Chromium doesn't support, sat an English name on
/// the left while the Persian names sat on the right.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class LeftToRightTextInPersianTests : AppPageTest
{
    private static readonly CultureInfo persian = CultureInfo.GetCultureInfo("fa-IR");

    private static string InPersian(string key) => AppStrings.ResourceManager.GetString(key, persian)!;

    [TestMethod]
    public async Task TheSignedInUsersEmail_Should_ReadAsTyped()
    {
        await using var server = await StartServer();

        // A new user has no full name, so the app calls her by her email, longer than the room the account menu has for it.
        var user = await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);
        await OpenInPersian(server, PageUrls.About);

        var menuButtonName = Page.GetByText(user.Email, new() { Exact = true }).Filter(new() { Visible = true });
        await ExpectLatinDigits(menuButtonName);
        await ExpectCutAtItsEnd(menuButtonName);

        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}", persian.Name);
        await Page.GetByRole(AriaRole.Tab, new() { Name = InPersian(nameof(AppStrings.Email)), Exact = true }).ClickAsync();

        var email = Page.GetByRole(AriaRole.Textbox, new() { Name = InPersian(nameof(AppStrings.Email)), Exact = true });
        await Expect(email).ToHaveValueAsync(user.Email);
        await ExpectLatinDigits(email);

        await Page.GoToInApp(PageUrls.About, persian.Name);
        await menuButtonName.ClickAsync();
        var inTheMenu = Page.Locator(".app-menu-callout").GetByText(user.Email, new() { Exact = true });
        await Expect(inTheMenu).ToHaveCountAsync(2);

        foreach (var text in await inTheMenu.AllAsync())
        {
            await ExpectCutAtItsEnd(text);
        }
    }

    [TestMethod]
    public async Task TheManagementLists_Should_ShowNamesAsTyped()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        // No full name, so the app calls her by her email.
        var email = $"latin-{suffix}-0123456789@example.com";
        var fullName = $"Ellen {suffix}";
        var namedEmail = $"ellen-{suffix}@example.com";
        Guid[] userIds = [await CreateUser(server, email, fullName: null, cancellationToken), await CreateUser(server, namedEmail, fullName, cancellationToken)];
        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);

        try
        {
            await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);
            await OpenInPersian(server, PageUrls.Users);

            var search = Page.GetByPlaceholder(InPersian(nameof(AppStrings.SearchUsersPlaceholder)));
            var users = Page.GetByRole(AriaRole.Listbox, new() { Name = InPersian(nameof(AppStrings.Users)), Exact = true }).GetByRole(AriaRole.Option);

            await search.FillAsync(email);
            await ExpectLatinDigits(search);
            await Expect(users).ToHaveCountAsync(1);

            await ExpectLatinDigits(users.GetByText(email, new() { Exact = true }));

            // The user's details name her by her email too, in their heading and their facts.
            await users.First.ClickAsync();
            var shown = Page.GetByText(email, new() { Exact = true }).Filter(new() { Visible = true });
            await Expect(shown.Nth(1)).ToBeVisibleAsync();

            foreach (var text in await shown.AllAsync())
            {
                await ExpectLatinDigits(text);
            }

            await search.FillAsync(fullName);
            await Expect(users).ToHaveCountAsync(1);

            await ExpectOnTheRightEdge(users.GetByText(fullName, new() { Exact = true }));
            await ExpectOnTheRightEdge(users.GetByText(namedEmail, new() { Exact = true }));

            await Page.GoToInApp(PageUrls.Roles, persian.Name);

            await Page.GetByPlaceholder(InPersian(nameof(AppStrings.SearchRolesPlaceholder))).FillAsync(AppRoles.GlobalAdmin);
            var roles = Page.GetByRole(AriaRole.Listbox, new() { Name = InPersian(nameof(AppStrings.UserGroups)), Exact = true }).GetByRole(AriaRole.Option);

            await ExpectOnTheRightEdge(roles.GetByText(AppRoles.GlobalAdmin, new() { Exact = true }));
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private async Task<AppTestServer> StartServer()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("The app runs in one language only.");
        }

        var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
                    .Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>Loaded rather than navigated to in the app, which keeps the language it runs in.</summary>
    private async Task OpenInPersian(AppTestServer server, string path)
    {
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"/{persian.Name}{path}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
    }

    /// <summary>A name too long for its box starts at the box's left edge, so the ellipsis takes its end.</summary>
    private async Task ExpectCutAtItsEnd(ILocator text)
    {
        await Expect(text).ToBeVisibleAsync();

        var rects = await text.EvaluateAsync<double[]>("""
            element => {
                const words = document.createRange();
                words.selectNodeContents(element);
                const text = words.getBoundingClientRect(), box = element.getBoundingClientRect();
                return [text.left, text.width, box.left, box.width];
            }
            """);
        var (textLeft, textWidth, boxLeft, boxWidth) = (rects[0], rects[1], rects[2], rects[3]);
        var shown = await text.TextContentAsync();

        Assert.IsGreaterThan(boxWidth, textWidth, $"\"{shown}\" fits, so nothing of it is cut.");
        Assert.AreEqual(boxLeft, textLeft, 1, $"\"{shown}\" starts {boxLeft - textLeft:0}px before its box, so its start is cut off.");
    }

    /// <summary>Persian's face of Persian digits comes first in a font stack only where 0 to 9 are to be drawn as ۰ to ۹.</summary>
    private async Task ExpectLatinDigits(ILocator text)
    {
        await Expect(text).ToBeVisibleAsync();

        var fontFamily = await text.EvaluateAsync<string>("element => getComputedStyle(element).fontFamily");
        var shown = await text.EvaluateAsync<string>("element => element.value || element.textContent");

        Assert.DoesNotContain("FD Digits", fontFamily, $"\"{shown}\" is drawn in {fontFamily}, which turns its digits Persian.");
    }

    /// <summary>A name keeps its own reading order, yet lines up on the right edge of its row.</summary>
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

    private static async Task<Guid> CreateUser(AppTestServer server, string email, string? fullName, CancellationToken cancellationToken)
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
