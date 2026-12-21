namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The sign-in and sign-up forms hold still while their page loads: the identity providers' row keeps its room until
/// they arrive, and the app, as it starts in the browser, keeps the providers the server's render found rather than
/// loading them again, so the email field never moves under the visitor's finger.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SignInHoldsStillWhileItLoadsTests : AppPageTest
{
    // Where the email field is in each frame the page paints, from the server's render on.
    private const string recordEmailFieldScript = """
        window.emailFieldTops = [];
        const record = () => {
            const field = document.querySelector('input[type=email]');
            if (field) window.emailFieldTops.push(Math.round(field.getBoundingClientRect().top + scrollY));
            requestAnimationFrame(record);
        };
        requestAnimationFrame(record);
        """;

    [TestMethod]
    public async Task SignInForm_Should_HoldStillWhileItLoads()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["Authentication:Google:ClientId"] = "not-a-real-client";
            configuration["Authentication:Google:ClientSecret"] = "not-a-real-secret";
            configuration["Authentication:GitHub:ClientId"] = "not-a-real-client";
            configuration["Authentication:GitHub:ClientSecret"] = "not-a-real-secret";
        }).Start(TestContext.CancellationToken);

        await Page.AddInitScriptAsync(recordEmailFieldScript);

        foreach (var page in (string[])[PageUrls.SignIn, PageUrls.SignUp])
        {
            await Page.GotoAsync(new Uri(server.WebAppAddress, page).ToString(), new() { WaitUntil = WaitUntilState.Commit });
            await Page.WaitForBlazorInteractive();
            await Expect(Page.Locator(".external-sign-in-button")).ToHaveCountAsync(2);
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            var tops = await Page.EvaluateAsync<int[]>("() => window.emailFieldTops");

            // A pixel is the app's font replacing the browser's in a line of text; a row of buttons is forty.
            Assert.IsNotEmpty(tops, $"On {page}, the email field never showed.");
            Assert.IsLessThanOrEqualTo(1, tops.Max() - tops.Min(), $"On {page}, the email field moved while the page loaded: {string.Join(" → ", tops.Distinct())}px from the top.");
        }
    }
}
