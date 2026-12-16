using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Client.Core.Components.Pages.Identity.Components;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Google's own sign-in button can be a pill, which it is where the design system's buttons are, beside the sign-in page's
/// other buttons. Rendered in memory on the web app's client services with the api client faked.
/// </summary>
[TestClass]
public class GoogleButtonTakesTheButtonsShapeTests
{
    private static readonly Dictionary<string, string> shapes = new()
    {
        ["fluent2"] = "rectangular",
        ["material"] = "pill",
        ["glass"] = "pill",
        ["basic"] = "rectangular"
    };

    [TestMethod, TestCategory("FastTest")]
    public async Task GoogleButtonTakesTheButtonsShape()
    {
        foreach (var designSystem in AppDesignSystems.All)
        {
            await using var ctx = CreateContext();

            ctx.Render<CascadingValue<AppDesignSystem>>(parameters => parameters
                .Add(p => p.Value, designSystem)
                .AddChildContent<OneTapSignInButton>());

            var render = ctx.JSInterop.VerifyInvoke("GoogleSignIn.render");

            Assert.Contains<object?>(shapes[designSystem.Key], render.Arguments, $"Google's button in {designSystem.Name} isn't drawn in the shape of its buttons.");
        }
    }

    /// <summary>A bUnit context with the web app's client services, a Google client id and an api that offers Google.</summary>
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var configuration = new ConfigurationManager();
        configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        configuration["ServerAddress"] = "http://localhost/";
        configuration["GoogleClientId"] = "app.apps.googleusercontent.com";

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

        var identityController = A.Fake<IIdentityController>();
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(new[] { "Google" });
        ctx.Services.AddSingleton(identityController);

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return ctx;
    }
}
