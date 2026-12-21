using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// On Blazor Server, the site's assistant reaches the api from the landing page's server: its feature switches over the
/// api's HttpClient and its answers over a hub connection of its own. Each reaches the api as the visitor it serves, the
/// address the api's limits count an anonymous caller by, rather than as the landing server, which every visitor would then
/// share (See the landing server's Program.Services.cs). A cookie stands in for the proxy that tells the landing page's
/// server who the visitor is.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheSitesAssistantCountsEachVisitorOnBlazorServerTests : AppPageTest
{
    private const string VisitorCookie = "test-visitor-ip";

    [TestMethod]
    public async Task TheSitesAssistantCountsEachVisitorOnBlazorServer()
    {
        ConcurrentQueue<(string Call, string? Ip)> calls = [];

        await using var server = new LandingTestServer(Context);
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(new VisitorFromCookie()),
                           configureTestAppServices: services =>
                           {
                               services.AddSingleton<IStartupFilter>(new RecordFeatureReads(calls));
                               services.Configure<HubOptions>(options => options.AddFilter(new RecordHubConnections(calls)));
                           })
            .Start(TestContext.CancellationToken);

        await using var secondContext = await NewBrowserContext(server.AppServer);

        await OpenTheAssistant(server, Page, "198.51.100.41");
        await OpenTheAssistant(server, await secondContext.NewPageAsync(), "198.51.100.42");

        string[] visitors = ["198.51.100.41", "198.51.100.42"];
        string[] Ips(string call) => [.. calls.Where(c => c.Call == call).Select(c => c.Ip ?? "none").Order()];

        // Server.Web reads the feature switches too, as itself (See ServerWebAppSettingsRefresher)
        var deadline = DateTimeOffset.UtcNow.AddMinutes(1);
        while ((Ips("hub").Length < 2 || visitors.Except(Ips("features")).Any()) && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100, TestContext.CancellationToken);
        }

        Assert.IsEmpty(visitors.Except(Ips("features")),
            $"The api counts the assistant's calls against another address than its visitor's: {string.Join(", ", Ips("features"))}.");
        Assert.AreSequenceEqual(visitors, Ips("hub"), "The api counts the assistant's hub against another address than its visitor's.");
    }

    private static async Task OpenTheAssistant(LandingTestServer server, IPage page, string ip)
    {
        await page.Context.AddCookiesAsync([new() { Name = VisitorCookie, Value = ip, Url = server.Address.ToString() }]);

        await page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForBlazorInteractive();

        await page.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelTitle, Exact = true }).ClickAsync();
    }

    /// <summary>The landing page's server takes the visitor's address from the cookie, as it does from its proxy's X-Forwarded-For.</summary>
    private sealed class VisitorFromCookie : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Cookies[VisitorCookie] is { } ip)
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
                }

                return nextMiddleware(context);
            });

            next(app);
        };
    }

    /// <summary>The address the api resolved for each read of the feature switches, once its forwarded headers have run.</summary>
    private sealed class RecordFeatureReads(ConcurrentQueue<(string Call, string? Ip)> calls) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                await nextMiddleware(context);

                if (context.Request.Path.Value?.EndsWith("/AppSettings/GetClientValues", StringComparison.OrdinalIgnoreCase) is true)
                {
                    calls.Enqueue(("features", context.Connection.RemoteIpAddress?.ToString()));
                }
            });

            next(app);
        };
    }

    /// <summary>The address the api resolved for each connection to its hub.</summary>
    private sealed class RecordHubConnections(ConcurrentQueue<(string Call, string? Ip)> calls) : IHubFilter
    {
        public Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
        {
            if (context.Hub.GetType().Name is "AppHub")
            {
                calls.Enqueue(("hub", context.Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString()));
            }

            return next(context);
        }
    }
}
