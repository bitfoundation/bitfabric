using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Fabric.Tests.Features.Configuration;

/// <summary>
/// Aspire 17 rebuilds a project with <c>-mt</c>, which the WebAssembly SDK can't build in (See SingleProcessBuildExtensions).
/// Aspire's own callback adds it first; <c>WithSingleProcessRebuild</c> must take it off the builds of the project it is
/// called on, and leave every other process's arguments alone.
/// </summary>
[TestClass]
public class RebuildRunsWithoutMultithreadingTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task TheRebuildOfAProjectWithAWebAssemblyClient_Should_RunWithoutMt()
    {
        // A builder of its own, without the app host's resources: none of them starts, and only these two get events.
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { Args = [], AssemblyName = typeof(Program).Assembly.GetName().Name, DisableDashboard = true });

        var serverWeb = builder.AddExecutable("serverweb", "dotnet", ".").WithSingleProcessRebuild();
        var other = builder.AddExecutable("other", "dotnet", ".");

        await using var app = builder.Build();
        await builder.Eventing.PublishAsync(new BeforeStartEvent(app.Services, app.Services.GetRequiredService<DistributedApplicationModel>()), TestContext.CancellationToken);

        Assert.DoesNotContain("-mt", await Arguments(builder, app, new Build("serverweb-rebuild", serverWeb.Resource), "build"),
            "The Rebuild of a project with a WebAssembly client still runs in MSBuild's multithreaded mode, which its ReadWasmProps task can't run in.");

        Assert.Contains("-mt", await Arguments(builder, app, new Build("other-rebuild", other.Resource), "build"),
            "The Rebuild of a project WithSingleProcessRebuild wasn't called on lost -mt too.");

        Assert.Contains("-mt", await Arguments(builder, app, new Build("serverweb-tool", serverWeb.Resource), "run"),
            "Only a build loses -mt.");
    }

    /// <summary>
    /// The arguments <paramref name="build"/> starts with: Aspire's callback, which adds <c>-mt</c>, then every callback the
    /// app host's handlers add as the resource starts, in that order.
    /// </summary>
    private async Task<List<object>> Arguments(IDistributedApplicationBuilder builder, DistributedApplication app, Build build, string verb)
    {
        build.Annotations.Add(new CommandLineArgsCallbackAnnotation(args =>
        {
            args.Add(verb);
            args.Add("-mt");
        }));

        await builder.Eventing.PublishAsync(new BeforeResourceStartedEvent(build, app.Services), TestContext.CancellationToken);

        var args = new List<object>();
        foreach (var callback in build.Annotations.OfType<CommandLineArgsCallbackAnnotation>())
        {
            await callback.Callback(new CommandLineArgsCallbackContext(args, build, TestContext.CancellationToken) { Logger = NullLogger.Instance });
        }

        return args;
    }

    /// <summary>A build of <paramref name="project"/> the way Aspire's Rebuild makes one: a dotnet process under the project.</summary>
    private sealed class Build(string name, IResource project) : ExecutableResource(name, "dotnet", "."), IResourceWithParent
    {
        public IResource Parent => project;
    }
}
