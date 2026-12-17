namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// On a phone, the sign-in page and the sign-in popup draw the email field, their main button and the third-party sign-in
/// buttons, the providers' icons and the iPhone app's own Sign in with Apple, at one height: the design system's large control.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SignInControlsShareOneHeightTests : AppPageTest
{
    private const int phoneWidth = 390, phoneHeight = 844;

    [TestMethod]
    public async Task SignInControls_Should_ShareOneHeight()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestWebAppServices: services => services.AddScoped<IOneTapSignInService, AppleSheetStandIn>(),
            configureTestConfiguration: configuration =>
            {
                // The stand-in is a service of the server, which draws the pages itself only under Blazor Server.
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
                configuration["Authentication:Google:ClientId"] = "not-a-real-client";
                configuration["Authentication:Google:ClientSecret"] = "not-a-real-secret";
                configuration["Authentication:GitHub:ClientId"] = "not-a-real-client";
                configuration["Authentication:GitHub:ClientSecret"] = "not-a-real-secret";
                configuration["Authentication:Apple:ClientId"] = "not.a.real.service";
                configuration["Authentication:Apple:KeyId"] = "NOTAREALID";
                configuration["Authentication:Apple:TeamId"] = "NOTAREALID";
            }).Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(phoneWidth, phoneHeight);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await AssertOneHeight("the sign-in page", Page.Locator("form").Filter(new() { Has = EmailField(Page) }), AppStrings.Continue);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.Locator("header .app-menu .bit-drm-btn").First.ClickAsync();
        await Page.Locator(".app-menu-callout").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();

        await AssertOneHeight("the sign-in popup", Page.GetByRole(AriaRole.Dialog).Filter(new() { Has = EmailField(Page) }), AppStrings.SendMagicLinkButtonText);
    }

    private static ILocator EmailField(ILocator scope) => scope.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.Email, Exact = true });

    private static ILocator EmailField(IPage page) => page.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.Email, Exact = true });

    private async Task AssertOneHeight(string where, ILocator form, string mainButton)
    {
        ILocator ThirdParty(string name) => form.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

        // The Apple icon among the providers', and the device's own Apple button under the main one.
        await Expect(ThirdParty(AppStrings.AppleSignInButtonText)).ToHaveCountAsync(2);

        // The frame of a field is what carries its minimum height, rather than the input inside it.
        var emailHeight = await EmailField(form).EvaluateAsync<double>("""
            input => {
                let frame = input.parentElement;
                while (!(parseFloat(getComputedStyle(frame).minHeight) > 0)) frame = frame.parentElement;
                return frame.getBoundingClientRect().height;
            }
            """);

        List<(string Name, ILocator Button)> buttons = [(mainButton, form.GetByRole(AriaRole.Button, new() { Name = mainButton, Exact = true }))];

        foreach (var name in (string[])[AppStrings.GoogleSignInButtonText, AppStrings.GitHubSignInButtonText, AppStrings.AppleSignInButtonText])
        {
            buttons.AddRange((await ThirdParty(name).AllAsync()).Select(button => (name, button)));
        }

        List<string> problems = [];

        foreach (var (name, button) in buttons)
        {
            var height = (await button.BoundingBoxAsync())!.Height;

            if (Math.Abs(height - emailHeight) > 1) problems.Add($"{name} is {height:0.#}px");
        }

        Assert.IsEmpty(problems, $"On {where}, at {phoneWidth}px wide in {AppDesignSystems.Current.Name}, the email field is {emailHeight:0.#}px tall but {string.Join(", ", problems)}.");
    }

    /// <summary>Apple's own sign-in sheet of the iPhone app, which the one-tap button opens; never opened here.</summary>
    private sealed class AppleSheetStandIn : IOneTapSignInService
    {
        public string Provider => "Apple";

        public bool IsSupported => true;

        public Task<(string IdToken, string? FullName)?> SignIn(CancellationToken cancellationToken) => Task.FromResult<(string, string?)?>(null);
    }
}
