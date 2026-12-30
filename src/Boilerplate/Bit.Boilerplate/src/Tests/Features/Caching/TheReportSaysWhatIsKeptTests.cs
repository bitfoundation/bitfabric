using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Configuration;
using Boilerplate.Server.Shared;
using Boilerplate.Server.Shared.Infrastructure.Services;
using Boilerplate.Shared.Infrastructure.Attributes;

namespace Boilerplate.Tests.Features.Caching;

[TestClass]
public class TheReportSaysWhatIsKeptTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The deployment report tells whoever looks for the reason of an old page which caches are on, a deployment whose
    /// settings name none included: both are off there.
    /// </summary>
    [TestMethod]
    [DataRow(null, null)]
    [DataRow("true", null)]
    [DataRow("false", "true")]
    public async Task TheReport_Should_SayWhichCachesKeepAnAnswer(string? outputCaching, string? edgeCaching)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ResponseCaching:EnableOutputCaching"] = outputCaching,
            ["ResponseCaching:EnableCdnEdgeCaching"] = edgeCaching
        }.Where(setting => setting.Value is not null)).Build();

        ServerSharedSettings settings = new();
        configuration.Bind(settings);

        var environment = A.Fake<IHostEnvironment>();
        environment.EnvironmentName = Environments.Production;

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new("localhost");
        httpContext.Request.Path = "/api/answer";
        httpContext.SetEndpoint(new Endpoint(requestDelegate: null, new EndpointMetadataCollection(new AppResponseCacheAttribute { MaxAge = 60 }), displayName: null));
        await new AppResponseCachePolicy(environment, settings).CacheRequestAsync(new OutputCacheContext { HttpContext = httpContext }, TestContext.CancellationToken);

        var report = DeploymentConfigurationReader.ReadShared(configuration, settings, environment);

        Assert.AreEqual(outputCaching is "true", report.OutputCachingEnabled);
        Assert.AreEqual(edgeCaching is "true", report.CdnEdgeCachingEnabled);
        Assert.AreEqual($"Output:{(report.OutputCachingEnabled ? 60 : -1)},Edge:{(report.CdnEdgeCachingEnabled ? 60 : -1)},Client:60", httpContext.Response.Headers["App-Cache-Response"].ToString(), "The report says something else than the caches do.");
    }
}
