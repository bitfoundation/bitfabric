//+:cnd:noEmit
using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;

namespace Boilerplate.Tests.Infrastructure;

/// <summary>
/// Lets go of what a stopped server would leave running or cached for the rest of the test run, where each of them would
/// keep the server, and all it holds, in memory while the run starts hundreds more (See specs/workarounds.md). The timers
/// of its clock stop with it too (See <see cref="TestTimeProvider"/>).
/// </summary>
public partial class AppTestServer
{
    private readonly List<PartitionedRateLimiter<HttpContext>> rateLimiters = [];

    /// <summary>
    /// Keeps the limiters of <paramref name="app"/>'s RateLimitingMiddleware as its pipeline is built, since the middleware
    /// never disposes them and their timers keep it, and the pipeline after it, alive (dotnet/aspnetcore#66434).
    /// </summary>
    private void TrackRateLimiters(WebApplication app)
    {
        var applicationBuilder = typeof(WebApplication).GetProperty("ApplicationBuilder", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(app)!;
        var middlewares = (List<Func<RequestDelegate, RequestDelegate>>)typeof(ApplicationBuilder).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(applicationBuilder)!;

        for (var index = 0; index < middlewares.Count; index++)
        {
            var middleware = middlewares[index];
            middlewares[index] = next =>
            {
                var invoke = middleware(next);

                if (invoke.Target?.GetType().FullName is "Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware")
                {
                    rateLimiters.AddRange(invoke.Target.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                        .Select(field => field.GetValue(invoke.Target))
                        .OfType<PartitionedRateLimiter<HttpContext>>());
                }

                return invoke;
            };
        }
    }

    private async Task ReleaseLeftovers()
    {
        foreach (var rateLimiter in rateLimiters)
        {
            await rateLimiter.DisposeAsync();
        }
        //#if (signalR == true)

        // AIFunctionFactory caches up to 512 tool descriptors for the whole process, under a key no MCP server tool repeats,
        // and each keeps the services of the server whose tool it describes.
        var toolDescriptors = typeof(Microsoft.Extensions.AI.AIFunctionFactory).GetNestedType("ReflectionAIFunctionDescriptor", BindingFlags.NonPublic)!
            .GetField("_descriptorCache", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        toolDescriptors.GetType().GetMethod("Clear")!.Invoke(toolDescriptors, null);
        //#endif
    }
}
