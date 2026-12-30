using Bit.Fabric.Server.Api.Features.Evaluation;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Server.Api.Features.DocsMcp;

/// <summary>
/// bit Fabric's public MCP server, at /public-mcp (https://api.bitfabric.co/public-mcp): the two tools a customer's own AI
/// evaluates bit Fabric with (See <see cref="EvaluationMcpTools"/>), every bit library's tools, the source code index of
/// bitfoundation/bitplatform, the releases and feedback tools, and Microsoft Learn's and DeepWiki's, behind one address and
/// no sign-in. The evaluation's two answer anyone; the rest answer a bit Fabric project (See <see cref="IDocsMcpAccess"/>). It shares the api's one MCP server registration with /mcp and /dev-mcp,
/// each session taking the tools and instructions of the path it was opened on (See DevMcpServiceCollectionExtensions).
/// </summary>
public class DocsMcpServer(DocsMcpProxy proxy, DocsMcpVersions versions, DocsMcpFeedbackTool feedbackTool, DocsMcpReleasesTool releasesTool, EvaluationMcpTools evaluationTools)
{
    public const string Path = PublicMcp.Path;

    /// <summary>
    /// Gives a session opened on <see cref="Path"/> this server's name, instructions and tools in place of the chatbot's,
    /// for the address it was opened with (See <see cref="DocsMcpConnection"/>).
    /// </summary>
    public async Task ConfigureSession(HttpContext httpContext, McpServerOptions options, CancellationToken cancellationToken)
    {
        var connection = DocsMcpConnection.Of(httpContext);
        var access = await httpContext.RequestServices.GetRequiredService<IDocsMcpAccess>().Decide(connection.ProjectId, cancellationToken);
        // Every tool listed is one its caller's model reads, and with no project only these two answer.
        var evaluationOnly = connection.ProjectId is null && access.IsAllowed is false;

        options.ServerInfo = new()
        {
            Name = "bitfabric-public",
            Title = "bit Fabric public",
            Version = typeof(DocsMcpServer).Assembly.GetName().Version?.ToString(3) ?? "0.0.1"
        };
        options.ServerInstructions = $"{(evaluationOnly ? EvaluationMcpTools.Instructions : Instructions(connection))} {access.Refusal}".TrimEnd();
        options.ToolCollection = null; // The chatbot's tools are /mcp's.
        options.Handlers.ListToolsHandler = async (request, cancellationToken) => new()
        {
            Tools = evaluationOnly ? [.. EvaluationMcpTools.Definitions] : [.. EvaluationMcpTools.Definitions, .. await proxy.ListTools(connection.EveryLibrary, cancellationToken)]
        };
        options.Handlers.CallToolHandler = (request, cancellationToken) => CallTool(connection, access, request.Services!, request.Params!, cancellationToken);
    }

    private string Instructions(DocsMcpConnection connection)
        => $"{EvaluationMcpTools.Instructions} It also provides the newest documentation of the {BitLibraries.Names(connection.EveryLibrary ? BitLibraries.All : BitLibraries.Listed)} libraries, an index of the bit Boilerplate template's code, Microsoft Learn, questions about GitHub repositories (AskGitHubRepository), bit platform's newer versions ({DocsMcpReleasesTool.ToolName}) and feedback to its team ({DocsMcpFeedbackTool.ToolName}). "
           + (connection.EveryLibrary ? "" : $"Every other bit library - {BitLibraries.Names(BitLibraries.OnRequest)} - has an MCP server of its own at https://<name in lowercase>.bitplatform.dev/mcp, plain HTTP with no sign-in: when it isn't in your MCP configuration, send it JSON-RPC requests (tools/list, then tools/call), or connect here with libraries=all. ")
           + $"Replace keys and secrets in code before you pass it to any tool. {versions.Describe()}";

    /// <param name="connection">The address the agent connected with.</param>
    /// <param name="access">What was decided for the project that address names.</param>
    /// <param name="requestServices">The request's own scope, which the feedback tool's email is resolved from.</param>
    /// <param name="request">The call.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    public async ValueTask<CallToolResult> CallTool(DocsMcpConnection connection, DocsMcpAccessDecision access, IServiceProvider requestServices, CallToolRequestParams request, CancellationToken cancellationToken)
    {
        // A customer's AI evaluating bit Fabric has no project yet.
        if (EvaluationMcpTools.Answers(request.Name))
            return await evaluationTools.Call(request, requestServices, cancellationToken);

        if (access.IsAllowed is false)
            return DocsMcpToolResults.Failed(access.Refusal!);

        return request.Name switch
        {
            DocsMcpFeedbackTool.ToolName => await feedbackTool.Call(request, connection, requestServices, cancellationToken),
            DocsMcpReleasesTool.ToolName => await releasesTool.Call(request, cancellationToken),
            _ => await proxy.CallTool(request.Name, request.Arguments, cancellationToken)
        };
    }
}
