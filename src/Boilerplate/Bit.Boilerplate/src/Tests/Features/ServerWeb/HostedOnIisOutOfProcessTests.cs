//+:cnd:noEmit
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
//#if (api == "Standalone")
using Boilerplate.Server.Api.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings;
//#endif

namespace Boilerplate.Tests.Features.ServerWeb;

/// <summary>
/// <c>DoNotParallelize</c>: the server runs as Production, where UseHttpsRedirection runs, and the environment is one value
/// for the whole test process.
/// </summary>
[TestClass, DoNotParallelize]
public class HostedOnIisOutOfProcessTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Out of process, the ASP.NET Core Module appends IIS's own hop to <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c>,
    /// and the forwarded headers pass of IIS integration takes that hop off before the app's pass reads the proxy's. Behind
    /// a proxy that reaches IIS over http, such as a Cloudflare Tunnel, the app with that pass turned off took IIS's http
    /// for the visitor's scheme, and sent every https request to the address it was already on.
    /// </summary>
    [TestMethod]
    public async Task AnHttpsRequest_Should_ReachTheApp_WhenIisHostsItOutOfProcess()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build(configureTestServices: services =>
                           {
                               // What UseIISIntegration registers when the ASP.NET Core Module starts the app.
                               services.Configure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
                               services.AddSingleton<IStartupFilter, IisForwardedHeadersFilter>();
                           },
                           configureTestConfiguration: configuration => configuration["ANCM_HTTPS_PORT"] = "443")
            .Start(TestContext.CancellationToken);

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };
        const string asset = "_framework/bit.blazor.web.es2019.js?v=1";

        using (var http = await client.GetAsync(asset, TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.TemporaryRedirect, http.StatusCode, "An http request isn't sent to https, so this test proves nothing.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, asset);
        // What a proxy on the same host sends IIS over http, and the hop the ASP.NET Core Module adds.
        request.Headers.Add("X-Forwarded-For", "203.0.113.7, 127.0.0.1");
        request.Headers.Add("X-Forwarded-Proto", "https, http");
        using var https = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, https.StatusCode, $"An https request is sent to {https.Headers.Location}.");
    }

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif

    /// <summary>
    /// Server.Web can call the api at a private address, such as a loopback binding of the api's IIS site, where the api
    /// knows that site's https port. The values saved on the App settings page, which it fetches from there as it starts,
    /// reach it only when the call carries the public address's scheme and host: otherwise the api sends it to https on
    /// the private host, and Server.Web keeps appsettings.json's values.
    /// </summary>
    [TestMethod]
    public async Task ASavedSetting_Should_ReachServerWeb_WhenItCallsTheApiAtAPrivateAddress()
    {
        const string key = "LlmsTxt:Summary";
        var saved = $"Rents bikes by the hour, {Guid.NewGuid():N}.";

        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build(configureTestConfiguration: configuration =>
                           {
                               configuration["ANCM_HTTPS_PORT"] = "443";
                               configuration["ServerAddress"] = "https://api.example.com/";
                               configuration["ServerSideHttpClientBaseAddress"] = server.ApiAppAddress.ToString();
                           })
            .Start(TestContext.CancellationToken);

        Assert.AreNotEqual(saved, server.WebApp.Services.GetRequiredService<IConfiguration>()[key], "Server.Web has the value already, so this test proves nothing.");

        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.ApiAppAddress })
        using (var http = await client.GetAsync($"api/v1/AppSettings/{nameof(IAppSettingsController.GetClientValues)}", TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.TemporaryRedirect, http.StatusCode, "The api doesn't send an http call to https, so this test proves nothing.");
        }

        await SetWholeAppValue(server, key, saved);

        try
        {
            // Server.Web fetches the values as it starts (See ServerWebAppSettingsRefresher).
            await server.RestartWebApp(TestContext.CancellationToken);

            Assert.AreEqual(saved, server.WebApp.Services.GetRequiredService<IConfiguration>()[key], "The value saved on the App settings page doesn't reach Server.Web.");
        }
        finally
        {
            await SetWholeAppValue(server, key, value: null);
        }
    }

    /// <summary>Saves the whole app's <paramref name="value"/> of <paramref name="key"/>, or deletes it when null.</summary>
    private async Task SetWholeAppValue(AppTestServer server, string key, string? value)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.AppSettings
            //#if (multitenant == true)
            .Where(row => row.TenantId == null)
            //#endif
            .Where(row => row.Key == key)
            .ExecuteDeleteAsync(TestContext.CancellationToken);

        if (value is not null)
        {
            await dbContext.AppSettings.AddAsync(new() { Key = key, Value = value }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(TestContext.CancellationToken);
    }
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#endif

    private sealed class IisForwardedHeadersFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseForwardedHeaders();
            next(app);
        };
    }
}
