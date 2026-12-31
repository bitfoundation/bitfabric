using Bunit;
using System.Web;
using Bit.BlazorUI;
using System.Collections.Specialized;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity.Components;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Signing in with the ID token of a device's own sign-in, Google's button and Android's sheet or Apple's sheet: it finds
/// the account the provider's icon would, or makes one, and ends as the icon's sign-in does, with the sign-in page's
/// address and its one-time code, so two-factor and the page she started on still apply.
/// </summary>
[TestClass]
public class IdTokenSignInTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task IdTokenSignIn()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: providers.Serve, configureTestConfiguration: providers.Configure).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        Task<string> SignInWith(string provider, string idToken, string? fullName = null, string? returnUrl = null)
        {
            return identityController.SignInWithIdToken(new() { Provider = provider, IdToken = idToken, FullName = fullName, ReturnUrl = returnUrl }, cancellationToken);
        }

        // A newcomer's Google account makes her account, with its email confirmed and its name, and the code the sign-in
        // page applies signs her in and takes her where she started.
        var googleSubject = Guid.NewGuid().ToString("N");
        var newcomer = MagicLinkSignInUtils.NewTestEmail();

        var signInPage = await SignInWith("Google", providers.Google(googleSubject, newcomer, name: "Sara Newcomer"), returnUrl: PageUrls.Settings);

        Assert.StartsWith($"{PageUrls.SignIn}?", signInPage);
        var query = QueryOf(signInPage);
        Assert.AreEqual(newcomer, query["email"]);
        Assert.AreEqual(PageUrls.Settings, query["return-url"]);
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = newcomer, Otp = query["otp"] }, cancellationToken));

        var user = await ReadUser(server, newcomer);
        Assert.IsTrue(user.EmailConfirmed);
        Assert.AreEqual("Sara Newcomer", user.FullName);

        // On the sign-in page she came to from Settings, the panel signs her in with the button's code and takes her back,
        // whichever tab she picked before tapping it.
        await using (var ctx = server.CreateBunitContext())
        {
            ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
            var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
            navigationManager.NavigateTo($"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(PageUrls.Settings)}");

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

            var phoneTab = cut.FindComponents<BitPivotItem>().Single(item => item.Instance.Key == nameof(SignInPanelTab.Phone)).Instance;
            await cut.InvokeAsync(() => cut.FindComponent<BitPivot>().Instance.OnChange.InvokeAsync(phoneTab));

            var oneTapButton = cut.FindComponent<OneTapSignInButton>().Instance;
            signInPage = await SignInWith("Google", providers.Google(googleSubject, newcomer), returnUrl: oneTapButton.ReturnUrl);
            await cut.InvokeAsync(() => oneTapButton.OnSignInPage.InvokeAsync(signInPage));

            cut.WaitForAssertion(() => Assert.AreEqual(PageUrls.Settings, new Uri(navigationManager.Uri).AbsolutePath), TimeSpan.FromSeconds(10));
        }

        // The same Google account finds the account it made, whatever email it has now, as the Google icon does.
        Assert.AreEqual(newcomer, QueryOf(await SignInWith("Google", providers.Google(googleSubject, MagicLinkSignInUtils.NewTestEmail())))["email"]);

        // Apple's sheet with the email of an account that has two-factor on signs in to that account, links Apple to it and
        // still asks for the second factor.
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.EnableTwoFactor(client, email, cancellationToken);

        var appleSubject = Guid.NewGuid().ToString("N");
        signInPage = await SignInWith("Apple", providers.Apple(appleSubject, email), fullName: "Ali Apple");

        Assert.AreEqual(email, QueryOf(signInPage)["email"]);
        Assert.IsTrue(await client.AuthManager.SignIn(new() { Email = email, Otp = QueryOf(signInPage)["otp"] }, cancellationToken), "Apple's sheet skipped the second factor.");
        Assert.IsTrue(await HasLogin(server, userId, "Apple", appleSubject));

        // A token made for another app, an expired one, or one whose email its provider hasn't verified signs no one in,
        // and links nothing to the account that has that email.
        var stranger = Guid.NewGuid().ToString("N");
        foreach (var refused in (string[])[providers.Google(stranger, email, audience: "another-app.apps.googleusercontent.com"),
                                          providers.Google(stranger, email, expiresIn: TimeSpan.FromMinutes(-6)),
                                          providers.Google(stranger, email, emailVerified: false)])
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignInWith("Google", refused));
        }

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignInWith("Facebook", providers.Google(stranger, email)));
        Assert.IsFalse(await HasLogin(server, userId, "Google", stranger));
    }

    /// <summary>
    /// Whoever reads the mailbox the provider has just confirmed passed the first step with it, so the second step's code goes
    /// there only when the provider named another address.
    /// </summary>
    [TestMethod]
    public async Task TheSecondStepsCode_Should_NotGoToTheEmailTheProviderConfirmed()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: providers.Serve, configureTestConfiguration: providers.Configure).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.EnableTwoFactor(client, email, cancellationToken);
        var subject = Guid.NewGuid().ToString("N");

        async Task AskForTheCodeAfterGoogleSaid(string googleEmail)
        {
            var signInPage = await identityController.SignInWithIdToken(new() { Provider = "Google", IdToken = providers.Google(subject, googleEmail) }, cancellationToken);
            await identityController.SendTwoFactorToken(new() { Email = email, Otp = QueryOf(signInPage)["otp"] }, cancellationToken);
        }

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => AskForTheCodeAfterGoogleSaid(email));
        Assert.AreEqual(nameof(AppStrings.NoOtherWayForTwoFactorToken), refusal.Key);

        await AskForTheCodeAfterGoogleSaid(MagicLinkSignInUtils.NewTestEmail());
        var code = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.TwoFactor, cancellationToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace(code.Token));
    }

    /// <summary>
    /// A provider's answer can come back while the page waits for a mailed code: its token takes the code's place whole, and
    /// signs in.
    /// </summary>
    [TestMethod]
    public async Task AProvidersAnswer_Should_SignInWhileTheCodeBoxIsOpen()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: providers.Serve, configureTestConfiguration: providers.Configure).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await using var ctx = server.CreateBunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo($"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(PageUrls.Settings)}&email={Uri.EscapeDataString(email)}");

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());
        var oneTapButton = cut.FindComponent<OneTapSignInButton>().Instance;

        await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SendMagicLinkButtonText).ClickAsync(new());
        cut.WaitForAssertion(() => cut.FindComponent<OtpPanel>(), TimeSpan.FromSeconds(30));

        var signInPage = await client.GetController<IIdentityController>().SignInWithIdToken(new() { Provider = "Google", IdToken = providers.Google(Guid.NewGuid().ToString("N"), email), ReturnUrl = PageUrls.Settings }, cancellationToken);
        await cut.InvokeAsync(() => oneTapButton.OnSignInPage.InvokeAsync(signInPage));

        cut.WaitForAssertion(() => Assert.AreEqual(PageUrls.Settings, new Uri(navigationManager.Uri).AbsolutePath), TimeSpan.FromSeconds(10));
    }

    private static NameValueCollection QueryOf(string signInPage) => HttpUtility.ParseQueryString(signInPage[signInPage.IndexOf('?')..]);

    private static async Task<User> ReadUser(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var normalizedEmail = email.ToUpperInvariant();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.NormalizedEmail == normalizedEmail);
    }

    private static async Task<bool> HasLogin(AppTestServer server, Guid userId, string provider, string subject)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserLogins.AnyAsync(l => l.UserId == userId && l.LoginProvider == provider && l.ProviderKey == subject);
    }
}
