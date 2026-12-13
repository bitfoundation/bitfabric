using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;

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

    private sealed class IisForwardedHeadersFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseForwardedHeaders();
            next(app);
        };
    }
}
