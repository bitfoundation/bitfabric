using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace Bit.Fabric.Tests.Features.AppHost;

/// <summary>
/// Published, Server.Web and the landing page call the api while they pre-render and in Blazor Server over the Docker
/// Compose network, and not at the api's public address: there the CDN would tell the api their server is the visitor, so
/// every such sign-in would be stored with the server's ip and location, and the api's rate limits would count all their
/// visitors as one caller.
/// </summary>
[TestClass]
public class PublishedServerSideCallsStayOnTheServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    [DataRow("serverweb")]
    [DataRow("landingpage")]
    public async Task PublishedServerSideCallsStayOnTheServer(string resourceName)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            ["--operation", "publish", "--publisher", "manifest",
             "--output-path", Path.Combine(Path.GetTempPath(), $"aspire-manifest-{Guid.NewGuid():N}.json")],
            TestContext.CancellationToken);

        // Server.Web hosts the api itself unless the api is standalone.
        var apiResourceName = builder.Resources.Any(resource => resource.Name is "serverapi") ? "serverapi" : "serverweb";

        var project = builder.Resources.OfType<ProjectResource>().Single(resource => resource.Name == resourceName);
        var environment = await project.GetEnvironmentVariableValuesAsync(DistributedApplicationOperation.Publish);

        Assert.AreEqual($"{{{apiResourceName}.bindings.http.url}}", environment.GetValueOrDefault("ServerSideHttpClientBaseAddress"),
            $"A published {resourceName} calls the api at its public address, through the CDN.");
    }

    /// <summary>
    /// A published Server.Web and landing page keep their data-protection keys in the persistent Redis: the old and the new
    /// container of a deployment, and the next deployment's, read the same keys, so a page rendered by one starts its
    /// circuit on another, and a page the edge kept from before a deployment still starts one.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("serverweb")]
    [DataRow("landingpage")]
    public async Task PublishedSitesKeepTheirKeysInRedis(string resourceName)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            ["--operation", "publish", "--publisher", "manifest",
             "--output-path", Path.Combine(Path.GetTempPath(), $"aspire-manifest-{Guid.NewGuid():N}.json")],
            TestContext.CancellationToken);

        var project = builder.Resources.OfType<ProjectResource>().Single(resource => resource.Name == resourceName);
        var environment = await project.GetEnvironmentVariableValuesAsync(DistributedApplicationOperation.Publish);

        Assert.IsTrue(environment.ContainsKey("ConnectionStrings__redis-persistent"),
            $"A published {resourceName} keeps its data-protection keys in its container, which the next deployment replaces.");
    }
}
