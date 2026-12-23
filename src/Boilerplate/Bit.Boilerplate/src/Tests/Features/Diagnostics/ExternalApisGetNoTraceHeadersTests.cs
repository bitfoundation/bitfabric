using System.Diagnostics;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;
using Boilerplate.Shared.Features.Statistics;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass, TestCategory("FastTest")]
public class ExternalApisGetNoTraceHeadersTests
{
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

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.example.com");
        request.Options.Set(new(RequestOptionNames.IControllerType), typeof(IStatisticsController));
        request.Options.Set(new(RequestOptionNames.ActionName), action);
        request.Options.Set(new(RequestOptionNames.ActionParametersInfo), new Dictionary<string, Type> { ["name"] = typeof(string), ["cancellationToken"] = typeof(CancellationToken) });

        propagator.Inject(activity, request, static (carrier, name, value) => ((HttpRequestMessage)carrier!).Headers.TryAddWithoutValidation(name, value));

        Assert.AreEqual(traced, request.Headers.Contains("traceparent"));
    }
}
