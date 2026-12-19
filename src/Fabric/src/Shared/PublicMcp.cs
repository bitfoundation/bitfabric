namespace Bit.Fabric.Shared;

// [mirror] bit Fabric's public MCP server - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/Api/PublicMcp.cs
/// <summary>
/// bit Fabric's public MCP server, on the api's own address, and the two tools a customer's own AI evaluates bit Fabric with
/// there, with no sign-in (bitfabric-internal/specs/home-page.md, "The AI evaluation"). Server.Api serves them (DocsMcpServer,
/// EvaluationMcpTools); the home page's prompt, llms.txt, the head of llms-full.txt and /evaluate.txt name them.
/// </summary>
public static class PublicMcp
{
    /// <summary>The server's path on the api's address.</summary>
    public const string Path = "/public-mcp";

    public const string EvaluateToolName = "EvaluateBitFabric";

    public const string AskToolName = "AskBitFabric";

    /// <summary>The server's address on the api at <paramref name="serverAddress"/>, such as https://api.bitfabric.co/public-mcp.</summary>
    public static string Address(Uri serverAddress) => new Uri(serverAddress, Path).ToString();
}
