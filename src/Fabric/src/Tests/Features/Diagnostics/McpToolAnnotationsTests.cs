using System.Reflection;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using ModelContextProtocol.Server;

namespace Bit.Fabric.Tests.Features.Diagnostics;

/// <summary>
/// Every tool the api declares with <see cref="McpServerToolAttribute"/>, on <c>/mcp</c> and <c>/dev-mcp</c> alike, states
/// the MCP spec's five tool annotations (bitfabric-internal/specs/getting-started.md, Decisions), so an AI client tells a tool
/// that only reads, which the project's AI client settings run without asking, from one that changes something.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class McpToolAnnotationsTests
{
    private static IEnumerable<(Type Type, MethodInfo Method)> DeclaredTools()
        => typeof(AppChatbot).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null)
                .Select(method => (type, method)));

    /// <summary>The annotations a client gets in tools/list, as the MCP server builds them from the attribute.</summary>
    private static ModelContextProtocol.Protocol.ToolAnnotations? AnnotationsOf(MethodInfo method)
        => (method.IsStatic ? McpServerTool.Create(method) : McpServerTool.Create(method, _ => null!)).ProtocolTool.Annotations;

    [TestMethod]
    public void EveryTool_Should_StateTheFiveAnnotations()
    {
        var tools = DeclaredTools().ToArray();
        Assert.IsNotEmpty(tools);

        foreach (var (type, method) in tools)
        {
            var annotations = AnnotationsOf(method);
            var name = $"{type.Name}.{method.Name}";

            Assert.IsNotNull(annotations, $"{name} has no annotations, so a client has to assume it might change something.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(annotations.Title), $"{name} has no title.");
            Assert.IsNotNull(annotations.ReadOnlyHint, $"{name} doesn't say whether it only reads.");
            Assert.IsNotNull(annotations.DestructiveHint, $"{name} doesn't say whether it is destructive.");
            Assert.IsNotNull(annotations.IdempotentHint, $"{name} doesn't say whether it is idempotent.");
            Assert.IsNotNull(annotations.OpenWorldHint, $"{name} doesn't say whether it reaches an open world.");

            if (annotations.ReadOnlyHint is true)
            {
                Assert.IsFalse(annotations.DestructiveHint, $"{name} only reads, so it destroys nothing.");
                Assert.IsTrue(annotations.IdempotentHint, $"{name} only reads, so calling it again changes nothing.");
            }
        }
    }

    [TestMethod]
    public void EveryDevMcpTool_Should_OnlyRead()
    {
        var devMcpTools = DeclaredTools().Where(tool => tool.Type.Namespace!.EndsWith(".DevMcp", StringComparison.Ordinal)).ToArray();
        Assert.IsNotEmpty(devMcpTools);

        foreach (var (type, method) in devMcpTools)
        {
            var annotations = AnnotationsOf(method);

            Assert.IsNotNull(annotations, $"{type.Name}.{method.Name} has no annotations.");
            Assert.IsTrue(annotations.ReadOnlyHint, $"{type.Name}.{method.Name} is on /dev-mcp, which only reads.");
            Assert.IsFalse(annotations.OpenWorldHint, $"{type.Name}.{method.Name} reads the deployment it runs in.");
        }
    }
}
