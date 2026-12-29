//+:cnd:noEmit
using Bunit;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity.SignUp;
using Boilerplate.Client.Core.Components.Pages.Identity.Components;
//#if (aspire == true)
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Signing in through an identity provider: it works end to end, the sign-in page offers only providers that can sign
/// someone in, a failed sign-in tells the user why on the page she started it from, and a crafted link to the sign-in page
/// can't show its own text as the app's message.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ExternalSignInTests : AppPageTest
{
    private const string FailedCallbackUrl = $"{PageUrls.SignIn}?error={nameof(AppStrings.BadRequestException)}";

    [TestMethod]
    public async Task ExternalSignIn()
    {
        var cancellationToken = TestContext.CancellationToken;

        //#if (aspire == true)
        // Keycloak's realm, with its seeded 'alice', is imported once the container is healthy.
        await TestsAssemblyInitializer.AspireApp.ResourceNotifications.WaitForResourceHealthyAsync("keycloak", cancellationToken);
        var keycloakUrl = TestsAssemblyInitializer.AspireApp.GetEndpoint("keycloak", "http").ToString().TrimEnd('/');
        //#endif

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            //#if (aspire == true)
            // The variable Aspire's WithReference(keycloak) sets, which makes the app offer Keycloak as a provider.
            configuration["KEYCLOAK_HTTP"] = keycloakUrl;
            //#endif
        }).Start(cancellationToken);

        // A link to the real site that carries its own error text, or one of the app's own messages out of context, shows
        // only the generic external sign-in error.
        foreach (var craftedError in (string[])["Your account was suspended. Call +1-555-0100 to restore access.", nameof(AppStrings.PasswordChangedSuccessfullyMessage)])
        {
            await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.SignIn}?error={Uri.EscapeDataString(craftedError)}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

            await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.ExternalSignInUnknownError)).ToBeVisibleAsync();
            await Expect(Page.GetByText(craftedError)).ToHaveCountAsync(0);
            await Expect(Page.GetByText(AppStrings.PasswordChangedSuccessfullyMessage)).ToHaveCountAsync(0);
        }

        // The app is an OAuth server for other apps, which is no way to sign in, so the sign-in page doesn't offer it.
        using (var httpClient = server.CreateRawHttpClient())
        {
            var providers = await httpClient.GetFromJsonAsync<string[]>("api/v1/Identity/GetSupportedExternalAuthSchemes", cancellationToken);
            Assert.DoesNotContain(AppAuthSchemes.OAUTH_BEARER, providers!);
        }

        // A failed external sign-in tells the user why, on the sign-in panel that started it, and only there; rendered in
        // memory, on a server of its own whose provider answers every sign-in with an error at once (a bUnit context
        // takes no service once it is made, so the provider is the server's).
        await using var failingProviderServer = new AppTestServer();
        await failingProviderServer.Build(configureTestServices: services =>
        {
            services.AddScoped<IExternalNavigationService>(sp => new FailingProvider(sp.GetRequiredService<PubSubService>()));
        }).Start(cancellationToken);

        await using (var ctx = failingProviderServer.CreateBunitContext())
        {
            var shownMessages = CaptureSnackBars(ctx, out var keepAlive);

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignInPanel>());

            ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, FailedCallbackUrl);
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            Assert.IsEmpty(shownMessages, "An answer to a sign-in the panel never started showed a message.");

            await cut.InvokeAsync(() => cut.FindComponent<ExternalIdentityProviders>().Instance.OnClick.InvokeAsync("Google"));
            Assert.AreEqual(AppStrings.BadRequestException, await FirstSnackBar(shownMessages));

            GC.KeepAlive(keepAlive);
        }

        // The sign-up page tells her too, and stays, rather than leaving for the sign-in page's generic error.
        await using (var ctx = failingProviderServer.CreateBunitContext())
        {
            var shownMessages = CaptureSnackBars(ctx, out var keepAlive);
            var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
            navigationManager.NavigateTo(PageUrls.SignUp);

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignUpPage>());

            await cut.InvokeAsync(() => cut.FindComponent<ExternalIdentityProviders>().Instance.OnClick.InvokeAsync("Google"));
            Assert.AreEqual(AppStrings.BadRequestException, await FirstSnackBar(shownMessages));
            Assert.AreEqual(PageUrls.SignUp, new Uri(navigationManager.Uri).AbsolutePath);

            GC.KeepAlive(keepAlive);
        }

        //#if (aspire == true)
        // Signing in through a real identity provider, on its own page, ends signed in. Keycloak names its users by their
        // user name.
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        var keycloakSignIn = await Page.RunAndWaitForPopupAsync(async () =>
        {
            await Page.WaitForBlazorInteractive();
            await Page.GetByTitle(AppStrings.KeycloakSignInButtonText).ClickAsync();
        });

        await keycloakSignIn.Locator("#username").FillAsync("alice");
        await keycloakSignIn.Locator("#password").FillAsync("alice");
        await keycloakSignIn.Locator("#kc-login").ClickAsync();

        await Expect(Page).ToHaveURLAsync(server.WebAppAddress.ToString());
        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync("alice");
        //#endif
    }

    /// <summary>The provider's answer comes to the api, which can have an address of its own, with no sign-in page on it.</summary>
    [TestMethod]
    public async Task ACancelledSignInAtTheProvider_Should_ReturnToTheWebAppsSignInPage()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Authentication:Google:ClientId"] = "test";
            configuration["Authentication:Google:ClientSecret"] = "test";
        }).Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.ApiAppAddress };
        using var response = await httpClient.GetAsync("signin-google?error=access_denied", TestContext.CancellationToken);

        Assert.AreEqual(new Uri(server.WebAppAddress, $"{PageUrls.SignIn}?error={nameof(AppStrings.ExternalSignInUnknownError)}"), response.Headers.Location);
    }

    private static List<string> CaptureSnackBars(BunitContext ctx, out Func<object?, Task> keepAlive)
    {
        var shownMessages = new List<string>();

        // PubSubService holds its handlers weakly, so the caller keeps this one alive.
        keepAlive = payload =>
        {
            if (payload is ValueTuple<string, string, BitColor> snackBar)
            {
                lock (shownMessages) shownMessages.Add(snackBar.Item1);
            }

            return Task.CompletedTask;
        };

        ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, keepAlive);

        return shownMessages;
    }

    private async Task<string?> FirstSnackBar(List<string> shownMessages)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(10);

        while (DateTimeOffset.UtcNow < deadline)
        {
            lock (shownMessages)
            {
                if (shownMessages.Count > 0)
                    return shownMessages[0];
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.CancellationToken);
        }

        return null;
    }

    /// <summary>An identity provider that answers the sign-in it is sent to with an error, through the app's callback.</summary>
    private sealed class FailingProvider(PubSubService pubSubService) : IExternalNavigationService
    {
        public Task NavigateTo(string url)
        {
            pubSubService.Publish(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, FailedCallbackUrl);
            return Task.CompletedTask;
        }
    }
}
