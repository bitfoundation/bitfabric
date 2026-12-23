using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Client.Core.Components.Layout.Diagnostic;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// BevTools' Features tab says which switches and features are on for the signed-in user now. Rendered in memory on the
/// app's own client services, so it needs no server and no browser.
/// </summary>
[TestClass]
public class AppFeaturesPanelTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task TheFeaturesTab_Should_ShowWhatIsOnForThisUser()
    {
        await using var ctx = CreateContext(configuration =>
        {
            configuration["FeatureSwitches:SignUp"] = "false";
            configuration["FeatureSwitches:BirthDateAndGender"] = "true";
        });

        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(AppClaimTypes.FEATURES, AppFeatures.Management.Users_View)], "Test"));

        var panel = ctx.Render<AppFeaturesPanel>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(user))));

        string StateOf(string key) => panel.FindAll(".row").Single(row => row.QuerySelector(".key")?.TextContent == key).Children.Last().TextContent.Trim();

        Assert.AreEqual("Off", StateOf("FeatureSwitches:SignUp"));
        Assert.AreEqual("On", StateOf("FeatureSwitches:BirthDateAndGender"));
        Assert.AreEqual("Yes", StateOf(nameof(AppFeatures.Management.Users_View)));
        Assert.AreEqual("No", StateOf(nameof(AppFeatures.Management.Users_Manage)));
    }

    /// <summary>A bUnit context with the services the web app's client registers, on the configuration the test gives.</summary>
    internal static BunitContext CreateContext(Action<IConfiguration> configure, Action<IServiceCollection>? configureServices = null)
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var configuration = new ConfigurationManager();
        configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        configuration["ServerAddress"] = "http://localhost/";
        configure(configuration);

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
        configureServices?.Invoke(ctx.Services);

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return ctx;
    }
}
