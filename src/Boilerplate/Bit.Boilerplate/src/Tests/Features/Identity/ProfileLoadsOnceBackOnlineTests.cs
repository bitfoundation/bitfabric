namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An app opened while the server can't be reached says so where the user's profile would be, and shows it as soon as the
/// server can be reached again or the user tries again, without a reload.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProfileLoadsOnceBackOnlineTests : AppPageTest
{
    [TestMethod]
    [DataRow(false, DisplayName = "The next call that gets through loads it")]
    [DataRow(true, DisplayName = "Try again loads it")]
    public async Task ProfileLoadsOnceBackOnline(bool tryAgain)
    {
        const string getCurrentUser = "**/api/v1/User/GetCurrentUser**";

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "false";
        }).Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var fullName = $"Back Online {Guid.NewGuid():N}";

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
                .Where(u => u.Id == user.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.FullName, fullName), cancellationToken);
        }

        await user.SignIn(Page, server);

        // The app starts again, and its call for the profile can't reach the server.
        var profileCallFailed = new TaskCompletionSource();
        await Page.RouteAsync(getCurrentUser, async route =>
        {
            await route.AbortAsync();
            profileCallFailed.TrySetResult();
        });
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}").ToString());
        await profileCallFailed.Task.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);
        await Page.WaitForBlazorInteractive();

        var fullNameField = Page.GetByLabel(AppStrings.FullName, new() { Exact = true });
        await Expect(Page.GetByText(AppStrings.LoadFailed, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fullNameField).ToHaveCountAsync(0);

        // The server can be reached again.
        await Page.UnrouteAsync(getCurrentUser);

        if (tryAgain)
        {
            await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TryAgain, Exact = true }).ClickAsync();
        }
        else
        {
            // The next call the app makes, the Sessions section's, tells it so.
            await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SessionsTitle }).ClickAsync();
            await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ProfileTitle }).ClickAsync();
        }

        await Expect(fullNameField).ToHaveValueAsync(fullName);
    }
}
