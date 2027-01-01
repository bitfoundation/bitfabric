using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;

namespace Boilerplate.Tests.Features.ServerWeb;

/// <summary>
/// The service worker keeps a home page with the app's files (See service-worker.published.js), for everyone who opens the
/// app on that device: the one a visitor who isn't signed in sees in FullOffline, which shows it on every start, and the
/// app's empty shell in AlwaysPrerender, which shows it when the server can't be reached.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class TheServiceWorkersHomePageTests : AppPageTest
{
    [TestMethod]
    [DataRow(ServiceWorkerMode.FullOffline)]
    [DataRow(ServiceWorkerMode.AlwaysPrerender)]
    public async Task TheKeptHomePage_Should_BeTheSameForEveryone(ServiceWorkerMode mode)
    {
        var worker = new PublishedServiceWorker();

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestServices: services => services.AddSingleton<IStartupFilter>(worker),
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:PrerenderEnabled"] = "true";
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
                configuration["WebAppRender:ServiceWorkerMode"] = mode.ToString();
            }).Start(TestContext.CancellationToken);

        var user = await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);

        // From here on no page of the app runs, which would write its own language back.
        await Page.GotoAsync(new Uri(server.WebAppAddress, "/alive").ToString());

        // A language other than the browser's, as the app keeps the one picked (See CultureService).
        await Context.AddCookiesAsync([new() { Name = CultureService.CultureCookieName, Value = Uri.EscapeDataString("c=fa-IR|uic=fa-IR"), Url = server.WebAppAddress.ToString() }]);

        worker.Version = "2";
        var keptPage = await Page.EvaluateAsync<string>("""
            async version => {
                const registration = await navigator.serviceWorker.getRegistration();
                await registration.update();
                // Until it waits, a new version fills its files over copies of the last one's.
                while (registration.waiting === null) await new Promise(resolve => setTimeout(resolve, 100));

                const name = (await caches.keys()).find(name => name.endsWith(` - ${version}`));
                return await (await (await caches.open(name)).match('/', { ignoreSearch: true })).text();
            }
            """, worker.Version);

        Assert.Contains("<html lang=\"fa-IR\"", keptPage);

        foreach (var content in (string[])[keptPage, KeptState(keptPage)])
        {
            Assert.DoesNotContain(user.Email, content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(user.Id.ToString(), content, StringComparison.OrdinalIgnoreCase);
        }

        // With the server away the browser would refuse to open anything the worker didn't keep.
        await server.DisposeAsync();
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.Commit });
    }

    /// <summary>What the page hands the app that starts on it, which it holds encoded.</summary>
    private static string KeptState(string page)
    {
        var state = ComponentState().Match(page).Groups["state"].Value;
        if (state is "") return "";

        return string.Concat(JsonSerializer.Deserialize<Dictionary<string, byte[]>>(Convert.FromBase64String(state))!.Values.Select(Encoding.UTF8.GetString));
    }

    [GeneratedRegex("<!--Blazor-WebAssembly-Component-State:(?<state>[^-]+)-->")]
    private static partial Regex ComponentState();

    /// <summary>A published app's service worker, where Development has one that keeps nothing, with no files but the ones it names itself.</summary>
    private sealed class PublishedServiceWorker : IStartupFilter
    {
        public string Version { get; set; } = "1";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                var script = context.Request.Path.Value switch
                {
                    "/service-worker.js" => await File.ReadAllTextAsync(ScriptPath(), context.RequestAborted),
                    "/service-worker-assets.js" => $"self.assetsManifest = {{ version: '{Version}', assets: [] }};",
                    _ => null
                };

                if (script is null)
                {
                    await nextMiddleware(context);
                    return;
                }

                context.Response.ContentType = "text/javascript";
                await context.Response.WriteAsync(script, context.RequestAborted);
            });

            next(app);
        };

        private static string ScriptPath()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                var path = Path.Combine(directory.FullName, "Client", "Boilerplate.Client.Web", "wwwroot", "service-worker.published.js");
                if (File.Exists(path)) return path;
            }

            throw new FileNotFoundException($"No service-worker.published.js was found above {AppContext.BaseDirectory}.");
        }
    }
}
