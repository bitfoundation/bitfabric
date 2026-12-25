//+:cnd:noEmit
using Bunit;
using Bit.BlazorUI;
using Microsoft.Extensions.Time.Testing;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Shared.Features.BackgroundJobs.Dtos;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Client.Core.Components.Pages.Management;
using Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A management page stays open when the confirmation that opened it ends, and what the user reads there next asks for a new
/// one, once however many ask together. What the page reads by itself asks for nothing and sends nothing until then.
/// </summary>
[TestClass, TestCategory("UITest")]
public class AnOpenPageOutlivesItsVerificationTests
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnOpenPage_Should_StayAndAskOnceForItsNextRead()
    {
        await using var server = await StartServer();

        await using var ctx = server.CreateBunitContext();
        await using var grant = await SignInVerified(server, ctx);
        var authManager = ctx.Services.GetRequiredService<AuthManager>();

        var cut = Open<UsersPage>(ctx);
        await cut.WaitForAssertionAsync(() => Assert.HasCount(1, cut.FindComponents<UsersPage>()), timeout);
        var page = cut.FindComponent<UsersPage>().Instance;

        await UntilTheVerificationEnds(ctx);
        await cut.InvokeAsync(() => authManager.RefreshToken(requestedBy: nameof(AnOpenPage_Should_StayAndAskOnceForItsNextRead)));

        Assert.AreSame(page, cut.FindComponent<UsersPage>().Instance, "The page the user works in was taken from them.");
        Assert.IsEmpty(cut.FindComponents<ElevatedAccessModal>(), "Nobody read anything yet.");

        // The page's own read, and two more at the same moment.
        var search = cut.InvokeAsync(() => cut.Find($"input[placeholder='{AppStrings.SearchUsersPlaceholder}']").Input("nobody"));
        var reads = new[] { cut.InvokeAsync(() => authManager.TryEnterElevatedAccessMode(TestContext.CancellationToken)), cut.InvokeAsync(() => authManager.TryEnterElevatedAccessMode(TestContext.CancellationToken)) };

        await cut.WaitForAssertionAsync(() => Assert.HasCount(1, cut.FindComponents<ElevatedAccessModal>()), timeout);
        await search;

        await cut.InvokeAsync(() => cut.FindComponent<ElevatedAccessModal>().Instance.OnResult!(false));

        foreach (var read in reads)
        {
            Assert.IsFalse(await read.WaitAsync(timeout, TestContext.CancellationToken));
        }

        await cut.WaitForAssertionAsync(() => Assert.IsEmpty(cut.FindComponents<ElevatedAccessModal>()), timeout);
        Assert.AreSame(page, cut.FindComponent<UsersPage>().Instance, "Closing the prompt closed the page.");

        // Another management page asks as it opens.
        cut = Open<RolesPage>(ctx);
        await cut.WaitForAssertionAsync(() => Assert.Contains(AppStrings.NotAuthorizedVerifyMessage, cut.Markup), timeout);
        Assert.IsEmpty(cut.FindComponents<RolesPage>());
    }

    [TestMethod]
    public async Task TheBackgroundJobsPage_Should_SendNothingByItselfOnceTheVerificationEnds()
    {
        await using var server = await StartServer();

        var reads = 0;
        var jobs = A.Fake<IBackgroundJobsController>();
        A.CallTo(() => jobs.GetOverview(A<CancellationToken>._)).ReturnsLazily(() => { Interlocked.Increment(ref reads); return Task.FromResult(new BackgroundJobsOverviewDto()); });

        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var ctx = server.CreateBunitContext(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));
            services.AddScoped(_ => jobs);
        });
        await using var grant = await SignInVerified(server, ctx);

        var cut = Open<BackgroundJobsPage>(ctx);
        await cut.WaitForAssertionAsync(() => Assert.IsGreaterThan(0, reads), timeout);

        var readsBefore = reads;
        clock.Advance(TimeSpan.FromSeconds(5));
        await cut.WaitForAssertionAsync(() => Assert.IsGreaterThan(readsBefore, reads, "The page doesn't keep itself current."), timeout);

        await UntilTheVerificationEnds(ctx);
        readsBefore = reads;

        for (var tick = 0; tick < 5; tick++)
        {
            clock.Advance(TimeSpan.FromSeconds(5));
            await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.CancellationToken);
        }

        Assert.AreEqual(readsBefore, reads, "The page went on reading by itself.");
        Assert.HasCount(1, cut.FindComponents<BackgroundJobsPage>());
        Assert.IsEmpty(cut.FindComponents<ElevatedAccessModal>(), "A page nobody is at asked for a code.");
    }

    /// <summary>Long enough for a page to open, short enough to wait out: the policy reads the machine's clock.</summary>
    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["Identity:ElevatedAccessExpiration"] = "0.00:00:20").Start(TestContext.CancellationToken);

        return server;
    }

    private async Task UntilTheVerificationEnds(BunitContext ctx)
    {
        var accessToken = await ctx.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        var endsIn = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetElevatedSessionExpiresOn() - DateTimeOffset.UtcNow;

        if (endsIn > TimeSpan.Zero)
        {
            await Task.Delay(endsIn.Value + TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        }
    }

    /// <summary>The page the way the app's router opens it, with the place its prompts open in.</summary>
    private static IRenderedComponent<CascadingAuthenticationState> Open<TPage>(BunitContext ctx) where TPage : IComponent
    {
        return ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<BitModalContainer>()
            .AddChildContent<AppAuthorizeRouteView>(view => view.Add(x => x.RouteData, new RouteData(typeof(TPage), new Dictionary<string, object?>()))));
    }

    /// <summary>Signs a new global admin in with a mailed code, which confirms it's them too.</summary>
    private async Task<TestAccountUtils.GlobalAdminGrant> SignInVerified(AppTestServer server, BunitContext ctx)
    {
        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, TestContext.CancellationToken);

        await client.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, TestContext.CancellationToken);
        var otp = await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.Otp, TestContext.CancellationToken);

        var authManager = ctx.Services.GetRequiredService<AuthManager>();
        await authManager.SignIn(new() { Email = email, Otp = otp.Token }, TestContext.CancellationToken);
        //#if (multitenant == true)
        Assert.IsTrue(await authManager.SwitchTenant(Server.Api.Features.Tenants.TenantConfiguration.FallbackTenantId, TestContext.CancellationToken));
        //#endif

        return grant;
    }
}
