using Bit.Fabric.Tests.Features.DevMcp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Tests.Features.Mcp;

[TestClass]
public class McpToolsDeclareWhatTheyDoTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Every MCP tool the app serves - the customer's future ones included - states the MCP spec's annotations, so an AI
    /// client runs a tool that only reads without asking and asks before one that changes something; every /dev-mcp tool
    /// only reads. The chatbot's /mcp, at both its addresses, serves a signed-in agent its tools and turns an anonymous
    /// caller away.
    /// </summary>
    [TestMethod]
    public async Task McpToolsDeclareWhatTheyDo()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // Its tools can push messages to any connected session of the caller, and this guard already shipped commented out once.
        foreach (var path in new[] { "mcp", "mcp/v1" })
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, await DevMcpTestUtils.ProbeInitialize(server, path, accessToken: null, cancellationToken), $"/{path} answered an anonymous caller.");
        }

        await using var client = server.CreateAppClient();
        await using var globalAdminGrant = (await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken)).Grant;
        var accessToken = await DevMcpTestUtils.AccessToken(client);

        await using (var devMcp = await DevMcpTestUtils.Connect(server, accessToken, "dev-mcp", cancellationToken))
        {
            var devTools = await devMcp.ListToolsAsync(cancellationToken: cancellationToken);
            Assert.IsNotEmpty(devTools);

            foreach (var tool in devTools)
            {
                AssertAnnotated(tool);
                Assert.IsTrue(tool.ProtocolTool.Annotations!.ReadOnlyHint, $"{tool.Name} is on /dev-mcp, which only reads.");
                Assert.IsFalse(tool.ProtocolTool.Annotations.OpenWorldHint, $"{tool.Name} reads the deployment it runs in.");
            }
        }

        await using (var chatbotMcp = await DevMcpTestUtils.Connect(server, accessToken, "mcp", cancellationToken))
        {
            var chatbotTools = await chatbotMcp.ListToolsAsync(cancellationToken: cancellationToken);
            Assert.IsNotEmpty(chatbotTools);

            foreach (var tool in chatbotTools)
            {
                AssertAnnotated(tool);
            }

            Assert.IsTrue(chatbotTools.Single(tool => tool.Name == "GetAppPages").ProtocolTool.Annotations!.ReadOnlyHint);
            Assert.IsFalse(chatbotTools.Single(tool => tool.Name == "RunProjectScans").ProtocolTool.Annotations!.ReadOnlyHint);

            var result = await chatbotMcp.CallToolAsync("GetAppPages", cancellationToken: cancellationToken);
            var text = result.Content.OfType<TextContentBlock>().First().Text;

            Assert.AreNotEqual(true, result.IsError, $"The tool call failed: '{text}'.");
            Assert.Contains(PageUrls.Projects, text, $"The tool must list the app's pages: '{text}'.");
        }

        // The address under the api version the controllers carry: the same chatbot tools, still none of /dev-mcp's.
        await using (var versionedMcp = await DevMcpTestUtils.Connect(server, accessToken, "mcp/v1", cancellationToken))
        {
            var tools = await versionedMcp.ListToolsAsync(cancellationToken: cancellationToken);

            Assert.Contains(tool => tool.Name == "GetAppPages", tools);
            Assert.DoesNotContain(tool => tool.Name == "GetHangfireStats", tools);
        }
    }

    private static void AssertAnnotated(McpClientTool tool)
    {
        var annotations = tool.ProtocolTool.Annotations;

        Assert.IsNotNull(annotations, $"{tool.Name} has no annotations, so a client has to assume it might change something.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(annotations.Title), $"{tool.Name} has no title.");
        Assert.IsNotNull(annotations.ReadOnlyHint, $"{tool.Name} doesn't say whether it only reads.");
        Assert.IsNotNull(annotations.DestructiveHint, $"{tool.Name} doesn't say whether it is destructive.");
        Assert.IsNotNull(annotations.IdempotentHint, $"{tool.Name} doesn't say whether it is idempotent.");
        Assert.IsNotNull(annotations.OpenWorldHint, $"{tool.Name} doesn't say whether it reaches an open world.");

        if (annotations.ReadOnlyHint is true)
        {
            Assert.IsFalse(annotations.DestructiveHint, $"{tool.Name} only reads, so it destroys nothing.");
            Assert.IsTrue(annotations.IdempotentHint, $"{tool.Name} only reads, so calling it again changes nothing.");
        }
    }
}
