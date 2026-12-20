namespace Bit.Fabric.LandingPage.Client.Infrastructure.Api;

// [mirror] bit Fabric's public MCP server - keep in sync with:
// - src/Shared/PublicMcp.cs
/// <summary>
/// bit Fabric's public MCP server, on the api's own address, and the two tools a customer's own AI evaluates bit Fabric with
/// there, with no sign-in (bitfabric-internal/specs/home-page.md, "The AI evaluation").
/// </summary>
public static class PublicMcp
{
    public const string Path = "/public-mcp";

    public const string EvaluateToolName = "EvaluateBitFabric";

    public const string AskToolName = "AskBitFabric";

    /// <summary>The server's address on the api at <paramref name="serverAddress"/>, such as https://api.bitfabric.co/public-mcp.</summary>
    public static string Address(Uri serverAddress) => new Uri(serverAddress, Path).ToString();
}
