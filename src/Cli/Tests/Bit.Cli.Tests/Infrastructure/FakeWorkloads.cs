using System.Text.Json;

namespace Bit.Cli.Tests.Infrastructure;

/// <summary>What the SDK answers bit's workload check with (See Workloads.Arguments).</summary>
public static class FakeWorkloads
{
    public const string Check = "msbuild -t:_GetRequiredWorkloads";

    public static string Missing(params string[] workloads) => JsonSerializer.Serialize(new
    {
        TargetResults = new Dictionary<string, object>
        {
            ["_GetRequiredWorkloads"] = new { Result = "Success", Items = workloads.Select(id => new { Identity = id }) }
        }
    });

    public static FakeProcessRunner LacksWorkloads(this FakeProcessRunner runner, params string[] workloads) => runner.On("dotnet", Check, 0, Missing(workloads));
}
