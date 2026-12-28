using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A form the server drew can be typed into before the app that listens to it has started. What is typed until then stays,
/// with the cursor in it, and reaches the form (See typedEarly.ts), and Enter pressed that early doesn't post it (See App.razor).
/// The test holds Blazor's script and then the app's own files, as Blazor empties the fields at both moments.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TypedBeforeTheAppStartsTests : AppPageTest
{
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task WhatIsTypedBeforeTheAppStarts_Should_ReachTheForm(string blazorMode)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = blazorMode;
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var startBlazor = await Hold(new Regex(@"/bit\.blazor\.web\.es2019\.js"));
        var appFiles = new Regex(@"/_blazor/negotiate|/_framework/dotnet\.");
        var startApp = await Hold(appFiles);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignUp).ToString(), new() { WaitUntil = WaitUntilState.Commit });

        var emailField = Page.GetByPlaceholder(AppStrings.EmailPlaceholder);
        var passwordField = Page.GetByPlaceholder(AppStrings.PasswordPlaceholder);
        var email = MagicLinkSignInUtils.NewTestEmail();

        await emailField.PressSequentiallyAsync(email);
        await passwordField.PressSequentiallyAsync("A-made-");
        await Page.Keyboard.PressAsync("Enter");

        await Page.RunAndWaitForRequestAsync(async () => startBlazor.SetResult(), appFiles);
        await Expect(passwordField).ToHaveValueAsync("A-made-");
        await Page.Keyboard.TypeAsync("up-pass-");

        startApp.SetResult();
        await Page.WaitForBlazorInteractive();
        await Expect(emailField).ToHaveValueAsync(email);
        await Expect(passwordField).ToHaveValueAsync("A-made-up-pass-");
        await Expect(passwordField).ToBeFocusedAsync();

        await Page.Keyboard.TypeAsync("1");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Confirm}.*{Uri.EscapeDataString(email)}"));
    }

    /// <summary>Holds the page's requests for <paramref name="url"/> until the result is set.</summary>
    private async Task<TaskCompletionSource> Hold(Regex url)
    {
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await Page.RouteAsync(url, async route =>
        {
            await released.Task;
            await route.ContinueAsync();
        });

        return released;
    }
}
