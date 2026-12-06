using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Pages.Settings.Account;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The code that confirms a new e-mail address or phone number arrives as a link to the account section, and the tab it
/// opens is the one that uses the code. The section shows one tab at a time and starts on Passwordless, so a link that
/// opens on any other tab does nothing at all: nothing fails, the address just never changes.
/// <para>
/// Rendered in memory on the app's own client services, with the api client faked, so it needs no server and no browser.
/// </para>
/// </summary>
[TestClass]
public class AccountSectionOpensOnTheLinksTabTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task AccountSectionOpensOnTheLinksTab()
    {
        // The link a change-e-mail message carries opens the Email tab, which changes the address with its code...
        await using (var ctx = CreateContext(out var userController))
        {
            (string? Email, string? Token) changedTo = default;
            A.CallTo(() => userController.ChangeEmail(A<ChangeEmailRequestDto>._, A<CancellationToken>._))
                .Invokes((ChangeEmailRequestDto request, CancellationToken _) => changedTo = (request.Email, request.Token));

            ctx.Services.GetRequiredService<NavigationManager>()
               .NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}?email=someone%40example.com&emailToken=123456");

            ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AccountSection>());

            Assert.AreEqual(("someone@example.com", "123456"), changedTo, "The change-e-mail link didn't change the address.");
        }

        // ...and the link a change-phone message carries opens the Phone tab, which changes the number with its code.
        await using (var ctx = CreateContext(out var userController))
        {
            (string? PhoneNumber, string? Token) changedTo = default;
            A.CallTo(() => userController.ChangePhoneNumber(A<ChangePhoneNumberRequestDto>._, A<CancellationToken>._))
                .Invokes((ChangePhoneNumberRequestDto request, CancellationToken _) => changedTo = (request.PhoneNumber, request.Token));

            ctx.Services.GetRequiredService<NavigationManager>()
               .NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}?phoneNumber=%2B15550100&phoneToken=123456");

            ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AccountSection>());

            Assert.AreEqual(("+15550100", "123456"), changedTo, "The change-phone link didn't change the number.");
        }
    }

    /// <summary>
    /// A bUnit context with the services the web app's client registers, an in-memory storage in place of the browser's,
    /// and a fake of the api's user controller, which the test sets up and checks.
    /// </summary>
    private static BunitContext CreateContext(out IUserController userController)
    {
        var ctx = new BunitContext();

        // Answers every JavaScript call with a default value, as the page needs none of them here.
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var configuration = new ConfigurationManager();
        configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        configuration["ServerAddress"] = "http://localhost/";

        // bUnit's placeholders for these throw once used; the app's own come from AddClientWebProjectServices.
        ctx.Services.RemoveAll<HttpClient>();
        ctx.Services.RemoveAll<IAuthorizationService>();
        ctx.Services.RemoveAll<AuthenticationStateProvider>();
        ctx.Services.RemoveAll<IAuthorizationPolicyProvider>();

        ctx.Services.AddSingleton<IConfiguration>(configuration);
        ctx.Services.AddLogging();
        ctx.Services.AddClientWebProjectServices(configuration);
        ctx.Services.AddScoped<ClientExceptionHandlerBase, WebClientExceptionHandler>();
        ctx.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://localhost/") });
        ctx.Services.AddBrowserlessClientServices();

        userController = A.Fake<IUserController>();
        ctx.Services.AddSingleton(userController);

        // Interactive, as in the browser: during pre-rendering the tab leaves the code for the interactive render.
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return ctx;
    }
}
