namespace Boilerplate.Tests.Features.Layout;

[TestClass, TestCategory("UITest"), Retry(2)]
public class OpeningTheAppWithoutItsServerTests : AppPageTest
{
    /// <summary>
    /// Nobody asked for the requests the app starts with, so when the server can't be reached the sign on the user's picture
    /// says it, and no message covers a page that works offline.
    /// </summary>
    [TestMethod]
    public async Task ALostConnection_Should_ShowNoMessageAsTheAppStarts()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly))
            .Start(TestContext.CancellationToken);

        await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);

        // The page comes from the browser's cache in an installed app, so only the api is out of reach here.
        await Context.RouteAsync("**/api/v1/**", route => route.AbortAsync());

        // The layout's request for the user's profile, and the update of the session.
        using SemaphoreSlim failures = new(0);
        Page.Console += (_, message) =>
        {
            if (message.Type is "error" && message.Text.Contains(nameof(TransientException), StringComparison.Ordinal)) failures.Release();
        };
        await Page.ReloadAsync();
        for (var i = 0; i < 2; i++)
        {
            Assert.IsTrue(await failures.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken), "The app started without a request to its server.");
        }

        // A message would show just after its failure is logged, and go by itself some seconds later, which Expect would wait for.
        await Page.WaitForTimeoutAsync(1_000);
        Assert.AreEqual(0, await Page.GetByText(AppStrings.TransientException).CountAsync());
    }
}
