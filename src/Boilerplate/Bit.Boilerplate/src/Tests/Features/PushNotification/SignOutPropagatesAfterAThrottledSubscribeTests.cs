using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Web.Infrastructure.Services;

namespace Boilerplate.Tests.Features.PushNotification;

[TestClass]
public class SignOutPropagatesAfterAThrottledSubscribeTests
{
    /// <summary>
    /// The push subscription and telemetry follow whoever is signed in. When the subscribe of a sign-in was throttled, the
    /// sign-out that followed was skipped, so pushes and telemetry kept naming the user who had signed out.
    /// <para>
    /// Rendered in memory on the app's own client services, with only the push service and the api's user controller
    /// faked, so it needs no server and no browser.
    /// </para>
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task SignOutPropagatesAfterAThrottledSubscribe()
    {
        var userId = Guid.NewGuid();
        var subscribeCalls = 0;

        var pushNotificationService = A.Fake<IPushNotificationService>();
        A.CallTo(() => pushNotificationService.Subscribe(A<CancellationToken>._))
            .ReturnsLazily(() => ++subscribeCalls is 2 ? Task.FromException(new TooManyRequestsException()) : Task.CompletedTask);

        await using var ctx = CreateContext(pushNotificationService);

        var cut = ctx.Render<AppClientCoordinator>();
        var telemetryContext = ctx.Services.GetRequiredService<ITelemetryContext>();

        Task Propagate(ClaimsPrincipal user, bool firstRun = false) =>
            cut.InvokeAsync(() => cut.Instance.PropagateAuthState(firstRun, Task.FromResult(new AuthenticationState(user))));

        await Propagate(IAuthTokenProvider.Anonymous(), firstRun: true);

        // The sign-in, whose subscribe is the throttled one.
        await Propagate(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(AppClaimTypes.SESSION_ID, Guid.NewGuid().ToString())], "Bearer")));

        Assert.AreEqual(2, subscribeCalls, "The sign-in didn't try to subscribe, so the rest of this test means nothing.");
        Assert.AreEqual(userId, telemetryContext.UserId);

        await Propagate(IAuthTokenProvider.Anonymous());

        Assert.AreEqual(3, subscribeCalls, "The sign-out was skipped, so the device's push subscription still belongs to the user who signed out.");
        Assert.IsNull(telemetryContext.UserId, "The sign-out was skipped, so telemetry still names the user who signed out.");
    }

    private static BunitContext CreateContext(IPushNotificationService pushNotificationService)
    {
        var ctx = new BunitContext();

        // Answers every JavaScript call with a default value.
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

        ctx.Services.AddScoped(_ => pushNotificationService);
        ctx.Services.AddScoped(_ => A.Fake<IUserController>());

        // Not interactive, so the coordinator sets nothing up on its first render and the test drives it.
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        return ctx;
    }
}
