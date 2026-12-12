namespace Bit.Fabric.Tests.Features.Culture;

/// <summary>
/// An email, a user name or another name a user typed reads in Persian the way it was typed. Persian draws 0 to 9 from a
/// face of Persian digits first in its fonts (See _rtl-fonts.scss), so an email that didn't opt out of it showed
/// user۳۴@example.com; and the account menu cut an English name at its start, the end of a right-to-left line.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class LeftToRightTextInPersianTests : AppPageTest
{
    private static readonly CultureInfo persian = CultureInfo.GetCultureInfo("fa-IR");

    private static string InPersian(string key) => AppStrings.ResourceManager.GetString(key, persian)!;

    [TestMethod]
    public async Task TheAccountName_Should_BeCutAtItsEnd_InTheAccountMenu()
    {
        await using var server = await StartServer();

        // A new user has no full name, so the account menu calls her by her email, longer than the room it has there.
        var user = await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);
        await OpenInPersian(server, PageUrls.Home);

        var menuButtonName = Page.GetByText(user.Email, new() { Exact = true }).Filter(new() { Visible = true });
        await ExpectCutAtItsEnd(menuButtonName);

        await menuButtonName.ClickAsync();
        var inTheMenu = Page.Locator(".app-menu-callout").GetByText(user.Email, new() { Exact = true });
        await Expect(inTheMenu).ToHaveCountAsync(2);

        foreach (var text in await inTheMenu.AllAsync())
        {
            await ExpectCutAtItsEnd(text);
        }
    }

    [TestMethod]
    public async Task TheSignedInEmail_Should_KeepLatinDigits()
    {
        await using var server = await StartServer();

        var user = await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);
        await OpenInPersian(server, PageUrls.Home);

        await ExpectLatinDigits(Page.GetByText(user.Email, new() { Exact = true }).Filter(new() { Visible = true }));

        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}", persian.Name);
        await Page.GetByRole(AriaRole.Tab, new() { Name = InPersian(nameof(AppStrings.Email)), Exact = true }).ClickAsync();

        var email = Page.GetByRole(AriaRole.Textbox, new() { Name = InPersian(nameof(AppStrings.Email)), Exact = true });
        await Expect(email).ToHaveValueAsync(user.Email);
        await ExpectLatinDigits(email);
    }

    [TestMethod]
    public async Task AnEmail_Should_KeepLatinDigits_OnTheUsersPage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer();

        var email = $"latin-{Guid.NewGuid():N}"[..20] + "-0123456789@example.com";
        var userId = await CreateUser(server, email, cancellationToken);

        try
        {
            await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
            await OpenInPersian(server, PageUrls.Users);

            var search = Page.GetByPlaceholder(InPersian(nameof(AppStrings.SearchUsersPlaceholder)));
            await search.FillAsync(email);
            await ExpectLatinDigits(search);
            var users = Page.GetByRole(AriaRole.Listbox, new() { Name = InPersian(nameof(AppStrings.Users)), Exact = true }).GetByRole(AriaRole.Option);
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
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => u.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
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

    private static async Task<Guid> CreateUser(AppTestServer server, string email, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // No full name, so the app calls her by her email.
        var user = new User
        {
            Id = Guid.CreateVersion7(),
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
