namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An app opened while the server can't be reached shows the user's profile as soon as it can again, without a reload.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProfileLoadsOnceBackOnlineTests : AppPageTest
{
    [TestMethod]
    public async Task ProfileLoadsOnceBackOnline()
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

        // Only the placeholder shows, as the profile is missing.
        var fullNameField = Page.GetByLabel(AppStrings.FullName, new() { Exact = true });
        await Expect(fullNameField).ToHaveCountAsync(0);

        // The server can be reached again, and the next call the app makes, the Sessions section's, tells it so.
        await Page.UnrouteAsync(getCurrentUser);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SessionsTitle }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.ProfileTitle }).ClickAsync();

        await Expect(fullNameField).ToHaveValueAsync(fullName);
    }
}
