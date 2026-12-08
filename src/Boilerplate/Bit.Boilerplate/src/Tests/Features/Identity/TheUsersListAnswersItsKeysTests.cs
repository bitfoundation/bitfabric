using Microsoft.AspNetCore.Identity;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>On Blazor Server, Ctrl+F focuses the Users list's search box, and the arrow keys, Home and End select its rows.</summary>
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

        // Other tests add users to the same database meanwhile, so the rows are searched down to users only this test has.
        var name = $"keys-{Guid.NewGuid():N}";
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

            for (var i = 1; i <= 3; i++)
            {
                var user = await userManager.FindByIdAsync((await TestUser.Create(server, cancellationToken)).Id.ToString());
                user!.FullName = $"{name} {i}";
                Assert.IsTrue((await userManager.UpdateAsync(user)).Succeeded);
            }
        }

        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
        await Page.GoToInApp(PageUrls.Users);

        var searchBox = Page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder);
        var rows = Page.GetByRole(AriaRole.Listbox, new() { Name = AppStrings.Users, Exact = true }).GetByRole(AriaRole.Option);

        await Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "false");
        await Expect(searchBox).Not.ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Control+F");

        await Expect(searchBox).ToBeFocusedAsync();

        await searchBox.FillAsync(name);

        await Expect(rows).ToHaveCountAsync(3);
        await Expect(rows.Last).ToContainTextAsync($"{name} 3");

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
