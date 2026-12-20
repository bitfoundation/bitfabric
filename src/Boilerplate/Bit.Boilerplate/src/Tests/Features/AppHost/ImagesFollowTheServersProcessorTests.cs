using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Publishing;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

#pragma warning disable ASPIREPIPELINES003 // ContainerTargetPlatform is experimental.

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// The app's images run on the environment's own server, so the CD builds them for its processor: the environment's
/// <c>SERVER_ARCHITECTURE</c> variable, x64 when it isn't set.
/// </summary>
[TestClass]
public class ImagesFollowTheServersProcessorTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    [DataRow(null, ContainerTargetPlatform.LinuxAmd64)]
    [DataRow("x64", ContainerTargetPlatform.LinuxAmd64)]
    [DataRow("arm64", ContainerTargetPlatform.LinuxArm64)]
    public async Task ImagesFollowTheServersProcessor(string? architecture, ContainerTargetPlatform expected)
    {
        var builder = await CreatePublishBuilder(architecture);
        var projects = builder.Resources.OfType<ProjectResource>().ToArray();
        await using var services = new ServiceCollection().BuildServiceProvider();

        Assert.IsNotEmpty(projects);

        foreach (var project in projects)
        {
            var options = new ContainerBuildOptionsCallbackContext(project, services, NullLogger.Instance, TestContext.CancellationToken, builder.ExecutionContext);
            foreach (var annotation in project.Annotations.OfType<ContainerBuildOptionsCallbackAnnotation>())
            {
                await annotation.Callback(options);
            }

            Assert.AreEqual(expected, options.TargetPlatform, $"{project.Name}'s image is built for another processor than SERVER_ARCHITECTURE={architecture}.");
        }
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task AnotherProcessorIsRefused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreatePublishBuilder("riscv64"));
    }

    private async Task<IDistributedApplicationTestingBuilder> CreatePublishBuilder(string? architecture)
    {
        string[] args = ["--operation", "publish", "--publisher", "manifest",
                         "--output-path", Path.Combine(Path.GetTempPath(), $"aspire-manifest-{Guid.NewGuid():N}.json")];

        return await DistributedApplicationTestingBuilder.CreateAsync<Program>(architecture is null ? args : [.. args, $"--SERVER_ARCHITECTURE={architecture}"], TestContext.CancellationToken);
    }
}
