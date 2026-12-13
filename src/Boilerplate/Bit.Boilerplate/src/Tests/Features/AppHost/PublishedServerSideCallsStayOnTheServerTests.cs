using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Aspire.Hosting.ApplicationModel;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// Published, Server.Web calls the api while it pre-renders and in Blazor Server over the Docker Compose network, and
/// not at the api's public address: there the CDN would tell the api this server is the visitor, so every such sign-in
/// would be stored with the server's ip and location, and the sign-in rate limiter would count them all as one caller.
/// </summary>
[TestClass]
public class PublishedServerSideCallsStayOnTheServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task PublishedServerSideCallsStayOnTheServer()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            ["--operation", "publish", "--publisher", "manifest",
             "--output-path", Path.Combine(Path.GetTempPath(), $"aspire-manifest-{Guid.NewGuid():N}.json")],
            TestContext.CancellationToken);

        // Server.Web hosts the api itself unless the api is standalone.
        var apiResourceName = builder.Resources.Any(resource => resource.Name is "serverapi") ? "serverapi" : "serverweb";

        var serverWeb = builder.Resources.OfType<ProjectResource>().Single(resource => resource.Name is "serverweb");
        var environment = await serverWeb.GetEnvironmentVariableValuesAsync(DistributedApplicationOperation.Publish);

        Assert.AreEqual($"{{{apiResourceName}.bindings.http.url}}", environment.GetValueOrDefault("ServerSideHttpClientBaseAddress"),
            "A published Server.Web calls the api at its public address, through the CDN.");
    }
}
