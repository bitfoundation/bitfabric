using Boilerplate.Server.Shared.Infrastructure.Services;
using Boilerplate.Shared.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;

namespace Boilerplate.Tests.Features.Configuration;

[TestClass]
public class TheServersAreSetUpOnceTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Every handler of a requirement runs each time it is checked, so a second registration doubles the work of each
    /// protected action and each AuthorizeView.
    /// </summary>
    [TestMethod]
    public async Task AFeature_Should_BeCheckedOnce()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        Assert.ContainsSingle(server.WebApp.Services.GetServices<IAuthorizationHandler>().OfType<FeatureRequirementHandler>());
    }

    /// <summary>
    /// ASP.NET Core takes ASPNETCORE_ENVIRONMENT=production for Production. An app that didn't would tell search engines to
    /// leave its pages out.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheEnvironmentsName_Should_CountInAnyCase()
    {
        Assert.IsTrue(AppEnvironment.Is(AppEnvironment.Current.ToUpperInvariant()));
        Assert.IsTrue(AppEnvironment.Is(AppEnvironment.Current.ToLowerInvariant()));
    }

    /// <summary>
    /// The telemetry goes to OTEL_EXPORTER_OTLP_ENDPOINT or, without one, to Belemetry:OtlpEndpoint, and the report on the
    /// deployment's settings knows both.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheSettingsReport_Should_KnowBothTelemetryAddresses()
    {
        foreach (var key in (string[])["OTEL_EXPORTER_OTLP_ENDPOINT", "Belemetry:OtlpEndpoint"])
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection([new(key, "https://telemetry.example/")]).Build();

            Assert.IsTrue(DeploymentConfigurationReader.IsOtlpExporterConfigured(configuration), key);
        }
    }
}
