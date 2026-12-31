using System.Diagnostics;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;
using Boilerplate.Shared.Features.Statistics;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass, TestCategory("FastTest")]
public class ExternalApisGetNoTraceHeadersTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The propagator Client.Web's Program sets keeps traceparent off an external api's request, whose CORS answer refuses
    /// it, such as the About page's to GitHub, and leaves it on the app's own.
    /// </summary>
    [TestMethod]
    [DataRow(nameof(IStatisticsController.GetGitHubStats), false)]
    [DataRow(nameof(IStatisticsController.GetNugetStats), true)]
    public void ExternalApisGetNoTraceHeaders(string action, bool traced)
    {
        var propagator = new TraceContextPropagator(DistributedContextPropagator.CreateDefaultPropagator());
        using var activity = new Activity("test").SetIdFormat(ActivityIdFormat.W3C).Start();

        using var request = CreateRequest(action);

        propagator.Inject(activity, request, static (carrier, name, value) => ((HttpRequestMessage)carrier!).Headers.TryAddWithoutValidation(name, value));

        Assert.AreEqual(traced, request.Headers.Contains("traceparent"));
    }

    /// <summary>The headers that describe the visitor, which Server.Web's HttpClient adds to every request, are for our own api.</summary>
    [TestMethod]
    [DataRow(nameof(IStatisticsController.GetGitHubStats), false)]
    [DataRow(nameof(IStatisticsController.GetNugetStats), true)]
    public async Task ExternalApis_Should_LearnNothingOfTheVisitor(string action, bool described)
    {
        string[] visitorHeaders = ["X-Forwarded-For", "X-Origin", "cf-ipcity", "Referer"];

        using var httpClient = new HttpClient(new RequestHeadersDelegatingHandler(A.Fake<ITelemetryContext>(), new OkHandler()));
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Browser/1.0");
        foreach (var header in visitorHeaders)
        {
            httpClient.DefaultRequestHeaders.Add(header, "https://app.example.com");
        }

        using var request = CreateRequest(action);
        await httpClient.SendAsync(request, TestContext.CancellationToken);

        Assert.AreSequenceEqual(described ? visitorHeaders : [], visitorHeaders.Where(request.Headers.Contains).ToArray());
        Assert.IsTrue(request.Headers.Contains("User-Agent"), "GitHub refuses a request without a user agent.");
    }

    private static HttpRequestMessage CreateRequest(string action)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "https://api.example.com");
        request.Options.Set(new(RequestOptionNames.IControllerType), typeof(IStatisticsController));
        request.Options.Set(new(RequestOptionNames.ActionName), action);
        request.Options.Set(new(RequestOptionNames.ActionParametersInfo), new Dictionary<string, Type> { ["name"] = typeof(string), ["cancellationToken"] = typeof(CancellationToken) });

        return request;
    }

    private sealed class OkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
