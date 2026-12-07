namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The Users list answers its keys on Blazor Server, where a keyboard from the page's own service scope never reaches the
/// browser: Ctrl+F puts the cursor in its search box, and the arrow keys, Home and End select the rows.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheUsersListAnswersItsKeysTests : AppPageTest
{
    [TestMethod]
    public async Task TheUsersListAnswersItsKeys()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
                    .Start(cancellationToken);

        // Two rows at least: the seeded admin and this one.
        await TestUser.Create(server, cancellationToken);

        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
        await Page.GoToInApp(PageUrls.Users);

        var searchBox = Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder);
        var rows = Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true }).GetByRole(AriaRole.Option);

        await Expect(rows.Nth(1)).ToBeVisibleAsync();
        await Expect(searchBox).Not.ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Control+F");

        await Expect(searchBox).ToBeFocusedAsync();

        await rows.First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");

        await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(rows.Nth(1)).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Home");

        await Expect(rows.First).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "false");

        await Page.Keyboard.PressAsync("End");

        await Expect(rows.Last).ToHaveAttributeAsync("aria-selected", "true");
    }
}
