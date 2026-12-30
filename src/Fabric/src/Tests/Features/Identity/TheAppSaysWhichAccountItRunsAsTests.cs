using System.Collections.Concurrent;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The whole app, rendered in memory over the real api, on a device with two accounts: nobody works as one of them believing
/// it is the other.
/// </summary>
[TestClass]
public class TheAppSaysWhichAccountItRunsAsTests
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnAccountThatTakesOver_Should_BeNamedOnItsPage()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = CreateContext(server);

        var nextAccount = await SignIn(server, ctx);
        var endedAccount = await SignIn(server, ctx);

        var app = ctx.Render<Routes>();
        await app.WaitForAssertionAsync(() => Assert.Contains(endedAccount.Email, app.Markup), timeout);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.IgnoreQueryFilters()
                .Where(session => session.UserId == endedAccount.UserId).ExecuteDeleteAsync(TestContext.CancellationToken);
        }

        await app.InvokeAsync(() => ctx.Services.GetRequiredService<AuthManager>().RefreshToken(requestedBy: "the next call"));

        var notice = string.Format(CultureInfo.CurrentCulture, AppStrings.AnotherAccountTookOver, endedAccount.Email, nextAccount.Email);
        await app.WaitForAssertionAsync(() => Assert.Contains(notice, WebUtility.HtmlDecode(app.Markup)), timeout);
    }

    /// <summary>The code in the link confirms the new email of the account the link was sent to, or of none.</summary>
    [TestMethod]
    [DataRow(true, DisplayName = "It is on the device")]
    [DataRow(false, DisplayName = "It isn't on the device")]
    public async Task ALinkForAnotherAccount_Should_OpenOnlyAsThatAccount(bool isOnDevice)
    {
        var emailChanges = new EmailChanges();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(emailChanges)).Start(TestContext.CancellationToken);
        await using var ctx = CreateContext(server);

        var linkUserId = isOnDevice ? (await SignIn(server, ctx)).UserId : Guid.NewGuid();
        await SignIn(server, ctx);

        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}?email=new%40example.com&emailToken=123456&{DeviceUserSessionDto.QueryParameter}={linkUserId}");

        var app = ctx.Render<Routes>();

        if (isOnDevice)
        {
            await app.WaitForAssertionAsync(() => Assert.Contains(linkUserId, emailChanges.UserIds), timeout);
            Assert.HasCount(1, emailChanges.UserIds.Distinct());
        }
        else
        {
            await app.WaitForAssertionAsync(() => Assert.Contains(AppStrings.LinkIsForAnotherAccount, WebUtility.HtmlDecode(app.Markup)), timeout);
            await app.WaitForAssertionAsync(() => Assert.DoesNotContain(PageUrls.Settings, navigationManager.Uri), timeout);
            Assert.IsEmpty(emailChanges.UserIds);
        }
    }

    [TestMethod]
    public async Task TheLastAccountsName_Should_GoWhenTheNewOnesDetailsFail()
    {
        var failingDetails = new FailingDetails();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(failingDetails)).Start(TestContext.CancellationToken);
        await using var ctx = CreateContext(server);

        var lastAccount = await SignIn(server, ctx);
        var app = ctx.Render<Routes>();
        await app.WaitForAssertionAsync(() => Assert.Contains(lastAccount.Email, app.Find(".top-bar").OuterHtml), timeout);

        failingDetails.IsOn = true;
        await SignIn(server, ctx);

        await app.WaitForAssertionAsync(() => Assert.DoesNotContain(lastAccount.Email, app.Find(".top-bar").OuterHtml), timeout);
    }

    private async Task<(string Email, Guid UserId)> SignIn(AppTestServer server, BunitContext ctx)
    {
        await using var otherDevice = server.CreateAppClient();
        var account = await TestAccountUtils.CreateAndSignIn(otherDevice, TestContext.CancellationToken);
        await TestAccountUtils.SetPassword(server, account.userId, TestContext.CancellationToken);

        await ctx.Services.GetRequiredService<AuthManager>().SignIn(new() { Email = account.email, Password = TestAccountUtils.Password, RememberMe = true }, TestContext.CancellationToken);

        return account;
    }

    private static BunitContext CreateContext(AppTestServer server)
    {
        var ctx = server.CreateBunitContext();
        ctx.JSInterop.Setup<Bit.Butil.UserAgentProperties>().SetResult(new()); // The app doesn't start without it.

        return ctx;
    }

    /// <summary>Who asked to change their email.</summary>
    private sealed class EmailChanges : IStartupFilter
    {
        public ConcurrentQueue<Guid> UserIds { get; } = [];

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Path.Value!.EndsWith(nameof(IUserController.ChangeEmail), StringComparison.Ordinal))
                {
                    var accessToken = context.Request.Headers.Authorization.ToString().Split(' ')[^1];
                    UserIds.Enqueue(IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetUserId());
                }

                return nextMiddleware();
            });

            next(app);
        };
    }

    private sealed class FailingDetails : IStartupFilter
    {
        public bool IsOn { get; set; }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (IsOn && context.Request.Path.Value!.EndsWith(nameof(IUserController.GetCurrentUser), StringComparison.Ordinal))
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return;
                }

                await nextMiddleware();
            });

            next(app);
        };
    }
}
