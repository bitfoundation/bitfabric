using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Aspire.Hosting.ApplicationModel;

namespace Boilerplate.Tests.Features.AppHost;

[TestClass]
public class AspireRunsWithoutAContainerRuntimeTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// On a computer without Docker or Podman, <c>aspire start</c> still runs the app: a container's named volume never
    /// gets ready there, and Aspire then ends the whole run.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task AspireRunsWithoutAContainerRuntime()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(["--DcpPublisher:ContainerRuntime=bit-missing-container-runtime"], TestContext.CancellationToken);

        var containers = builder.Resources.OfType<ContainerResource>().ToArray();

        Assert.Contains("keycloak", containers.Select(container => container.Name).ToArray(), "The app host's containers must stay in the model.");

        var withVolumes = containers.Where(container => container.Annotations.OfType<ContainerMountAnnotation>().Any(mount => mount.Type is ContainerMountType.Volume)).Select(container => container.Name).ToArray();

        Assert.IsEmpty(withVolumes, $"A named volume never gets ready without a container runtime, and Aspire then ends the whole run: {string.Join(", ", withVolumes)}.");
    }
}
