using Microsoft.Extensions.Logging;

namespace Aspire.Hosting.ApplicationModel;

/// <summary>
/// Aspire 17 builds a project in MSBuild's multithreaded mode (<c>-mt</c>) in the dashboard's Rebuild, and in the build it
/// runs before starting the projects added with <c>AddDotnetProject</c>. The WebAssembly SDK's <c>ReadWasmProps</c> task
/// can't run in that mode, so a project with a WebAssembly client fails to build
/// (https://github.com/microsoft/aspire/issues/20709). Remove this once the SDK's WebAssembly pack carries
/// https://github.com/dotnet/runtime/pull/137426, or once Aspire's <c>Aspire:Dotnet:DisableMultithreadedBuild</c> setting
/// is out (17.1). See bitfabric-internal/specs/workarounds.md.
/// </summary>
public static class SingleProcessBuildExtensions
{
    extension<T>(IResourceBuilder<T> builder) where T : IResource
    {
        /// <summary>
        /// Takes <c>-mt</c> off this project's builds: the dashboard's Rebuild of it, and every build it waits for before it
        /// starts, which is where Aspire builds all the projects together.
        /// </summary>
        public IResourceBuilder<T> WithSingleProcessRebuild()
        {
            var appBuilder = builder.ApplicationBuilder;

            if (appBuilder.ExecutionContext.IsPublishMode)
                return builder;

            // Aspire adds -mt in a BeforeResourceStartedEvent handler of its own, subscribed before the app host's code runs.
            // This one subscribes in BeforeStartEvent, so it runs after Aspire's and its argument callback comes after the -mt.
            appBuilder.Eventing.Subscribe<BeforeStartEvent>((_, _) =>
            {
                appBuilder.Eventing.Subscribe<BeforeResourceStartedEvent>((@event, _) =>
                {
                    if (@event.Resource is ExecutableResource { Command: "dotnet" } build && Builds(builder.Resource, build))
                    {
                        lock (build.Annotations)
                        {
                            if (build.Annotations.OfType<SingleProcessBuildAnnotation>().Any() is false)
                            {
                                build.Annotations.Add(new SingleProcessBuildAnnotation(build.Name));
                            }
                        }
                    }

                    return Task.CompletedTask;
                });

                return Task.CompletedTask;
            });

            return builder;
        }
    }

    /// <summary>
    /// Whether <paramref name="build"/> is the dashboard's Rebuild of <paramref name="project"/>, or a build it waits for before
    /// it starts. The build Aspire runs first can be a chain of builds, each waiting for the one before it.
    /// </summary>
    private static bool Builds(IResource project, ExecutableResource build)
    {
        if (build is IResourceWithParent { Parent: var parent } && ReferenceEquals(parent, project))
            return true;

        var seen = new HashSet<IResource>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<IResource>([project]);

        while (pending.TryPop(out var resource))
        {
            IResource[] waitedFor;
            lock (resource.Annotations)
            {
                waitedFor = [.. resource.Annotations.OfType<WaitAnnotation>()
                    .Where(wait => wait.WaitType is WaitType.WaitForCompletion)
                    .Select(wait => wait.Resource)];
            }

            foreach (var waited in waitedFor)
            {
                if (ReferenceEquals(waited, build))
                    return true;

                if (seen.Add(waited))
                {
                    pending.Push(waited);
                }
            }
        }

        return false;
    }

    private sealed class SingleProcessBuildAnnotation(string buildName) : CommandLineArgsCallbackAnnotation((CommandLineArgsCallbackContext context) =>
    {
        if (context.Args.Count is 0 || context.Args[0] is not "build")
            return Task.CompletedTask;

        var removed = false;
        while (context.Args.Remove("-mt"))
        {
            removed = true;
        }

        if (removed)
        {
            context.Logger.LogInformation("{Build} builds without -mt, which the WebAssembly SDK can't run in (microsoft/aspire#20709).", buildName);
        }

        return Task.CompletedTask;
    });
}
