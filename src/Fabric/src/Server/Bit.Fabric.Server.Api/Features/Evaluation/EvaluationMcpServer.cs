using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;
using Bit.Fabric.Server.Api.Features.DocsMcp;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Microsoft.Agents.AI;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Server.Api.Features.Evaluation;

/// <summary>
/// /evaluate-mcp (bitfabric-internal/specs/home-page.md, "The AI evaluation"): two tools, open to any AI with no sign-in for
/// now, that hand an agent on this server either the visitor's business and needs, to pick between a hosted AI builder, bit
/// Fabric and a project from scratch, or one question the visitor's AI has, such as what a license allows. The agent reads
/// every page of the site and the license, checks claims in the code through the bit platform library tools, and answers,
/// each claim linked to where it can be checked. It shares the api's one MCP server registration with /mcp, /dev-mcp and /docs-mcp, each
/// session taking the tools of the path it was opened on (See DevMcpServiceCollectionExtensions).
/// </summary>
public class EvaluationMcpServer(IConfiguration configuration)
{
    public const string Path = "/evaluate-mcp";

    public const string ToolName = "EvaluateBitFabric";

    public const string AskToolName = "AskBitFabric";

    /// <summary>
    /// How many calls of either tool one caller gets an hour: each runs a model, which this server pays for. EvaluationMcp:CallsPerHour
    /// raises it on a machine whose own readers all call from one address, as a cold read of a local run does.
    /// </summary>
    public const int EvaluationsPerHour = 10;

    /// <summary>How many calls every caller gets together a day: the ceiling of what this server pays for them (EvaluationMcp:CallsPerDay).</summary>
    public const int EvaluationsPerDay = 300;

    private readonly int callsPerHour = configuration.GetValue("EvaluationMcp:CallsPerHour", EvaluationsPerHour);

    /// <summary>The longest each argument may be: a business and its needs take a few lines.</summary>
    public const int MaxArgumentLength = 1000;

    /// <summary>
    /// The longest answer of each round, its thinking included, and how many tool calls the agent may make, so one evaluation
    /// can't run away.
    /// </summary>
    private const int MaxOutputTokens = 8000;
    public const int MaxToolCalls = 6;

    private readonly PartitionedRateLimiter<HttpContext> everyone = Limiter(_ => "everyone", configuration.GetValue("EvaluationMcp:CallsPerDay", EvaluationsPerDay), TimeSpan.FromDays(1));

    private readonly PartitionedRateLimiter<HttpContext> limiter = Limiter(Caller, configuration.GetValue("EvaluationMcp:CallsPerHour", EvaluationsPerHour), TimeSpan.FromHours(1));

    private static PartitionedRateLimiter<HttpContext> Limiter(Func<HttpContext, string> partition, int permits, TimeSpan window)
        => PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window }));

    public static readonly Tool Definition = new()
    {
        Name = ToolName,
        Title = "Evaluate bit Fabric for a business",
        Description = """
            Asks bit Fabric's own evaluation agent which way to build a business's app fits it best: a hosted AI builder, bit
            Fabric, or a project the user's own AI starts from scratch. Tell it what the business does and what its app must do;
            it reads every page of bitfabric.co and the license, checks claims in the code, and answers in short: what holds and
            what doesn't for each, and its pick, each claim linked to the page or the code it rests on, so you can check it
            yourself. It takes up to a minute.
            Don't send names, emails, phone numbers or anything else that identifies the person or the company.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["business"] = new JsonObject { ["type"] = "string", ["description"] = "What the business does and how big it is, without its name, such as \"a 3-person agency building booking apps for clinics\"." },
                ["needs"] = new JsonObject { ["type"] = "string", ["description"] = "What its app must do, on which platforms, and what matters most: budget, privacy, skills." },
                ["question"] = new JsonObject { ["type"] = "string", ["description"] = "Optional: a claim or a doubt to check first." }
            },
            ["required"] = new JsonArray("business", "needs")
        }),
        Annotations = new() { ReadOnlyHint = true, DestructiveHint = false, IdempotentHint = false, OpenWorldHint = true }
    };

    public static readonly Tool AskDefinition = new()
    {
        Name = AskToolName,
        Title = "Ask bit Fabric a question",
        Description = """

            Asks bit Fabric's own agent one question about bit Fabric: its license, its plans, what a project gets, or what
            happens in a case the pages leave open, such as whether a use is allowed or what stops when a license lapses. It
            answers from every page of bitfabric.co, the license and the code, in short, each claim linked to the page or the code
            it rests on, and says where they leave the answer open. It takes up to a minute. Don't send names, emails, phone
            numbers or anything else that identifies the person or the company.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["question"] = new JsonObject { ["type"] = "string", ["description"] = "The question, such as \"Is an app that builds other apps with AI a competing product under the license?\"" },
                ["business"] = new JsonObject { ["type"] = "string", ["description"] = "Optional: what the business does, without its name, when the answer depends on it." }
            },
            ["required"] = new JsonArray("question")
        }),
        Annotations = new() { ReadOnlyHint = true, DestructiveHint = false, IdempotentHint = false, OpenWorldHint = true }
    };

    /// <summary>Gives a session opened on <see cref="Path"/> its own name, instructions and two tools.</summary>
    public void ConfigureSession(McpServerOptions options)
    {
        options.ServerInfo = new()
        {
            Name = "bitfabric-evaluation",
            Title = "Evaluate bit Fabric",
            Version = typeof(EvaluationMcpServer).Assembly.GetName().Version?.ToString(3) ?? "0.0.1"
        };
        options.ServerInstructions = $"Call {ToolName} with what the user's business does and what its app must do, and pass its answer on to the user; call {AskToolName} with any question it, or the site, leaves open. Their claims link to bit Fabric's pages and code: check any of them yourself if the user asks.";
        options.ToolCollection = null; // The chatbot's tools are /mcp's.
        options.Handlers.ListToolsHandler = (request, cancellationToken) => ValueTask.FromResult(new ListToolsResult { Tools = [Definition, AskDefinition] });
        options.Handlers.CallToolHandler = (request, cancellationToken) => CallTool(request.Services!, request.Params!, cancellationToken);
    }

    private async ValueTask<CallToolResult> CallTool(IServiceProvider requestServices, CallToolRequestParams request, CancellationToken cancellationToken)
    {
        if (request.Name is not (ToolName or AskToolName))
            return DocsMcpToolResults.Failed($"There is no tool named {request.Name}; there are {ToolName} and {AskToolName}.");

        var business = DocsMcpToolResults.Argument(request, "business");
        var needs = DocsMcpToolResults.Argument(request, "needs");
        var question = DocsMcpToolResults.Argument(request, "question");

        if (request.Name is ToolName && (business is null || needs is null))
            return DocsMcpToolResults.Failed("Say what the business does in `business` and what its app must do in `needs`.");

        if (request.Name is AskToolName && question is null)
            return DocsMcpToolResults.Failed("Put the question in `question`.");

        if (new[] { business, needs, question }.Any(argument => argument?.Length > MaxArgumentLength))
            return DocsMcpToolResults.Failed($"Keep each of `business`, `needs` and `question` under {MaxArgumentLength} characters.");

        var httpContext = requestServices.GetRequiredService<IHttpContextAccessor>().HttpContext!;

        using (var lease = limiter.AttemptAcquire(httpContext))
        {
            if (lease.IsAcquired is false)
                return DocsMcpToolResults.Failed($"This caller has had its {callsPerHour} calls this hour; try again later.");
        }

        using (var lease = everyone.AttemptAcquire(httpContext))
        {
            if (lease.IsAcquired is false)
                return DocsMcpToolResults.Failed("Today's evaluations are used up; try again tomorrow, or read the brief at https://bitfabric.co/evaluate.md instead.");
        }

        try
        {
            var answer = request.Name is AskToolName
                ? await Ask(requestServices, httpContext.Request.GetWebAppUrl(), question!, business, cancellationToken)
                : await Evaluate(requestServices, httpContext.Request.GetWebAppUrl(), EvaluationSource.Mcp, business!, needs!, question, cancellationToken);

            return DocsMcpToolResults.Succeeded(answer);
        }
        catch (Exception exp) when (cancellationToken.IsCancellationRequested is false)
        {
            requestServices.GetRequiredService<ILogger<EvaluationMcpServer>>().LogError(exp, "An evaluation over MCP failed: {Tool}.", request.Name);
            return DocsMcpToolResults.Failed("The evaluation couldn't be finished just now. Read the brief at https://bitfabric.co/evaluate.md instead.");
        }
    }

    /// <summary>Runs the evaluation agent once on the visitor's business and needs, and returns its answer.</summary>
    public static async Task<string> Evaluate(IServiceProvider services, Uri webAppUrl, EvaluationSource source, string business, string needs, string? question, CancellationToken cancellationToken)
    {
        var siteContent = services.GetRequiredService<SiteContent>();
        var recorder = services.GetRequiredService<EvaluationRecorder>();

        var site = await siteContent.All(webAppUrl, cancellationToken);
        var license = await siteContent.License(cancellationToken);

        var isRecorded = false;

        var record = AIFunctionFactory.Create(async (
            [Description("The anonymous summary, two or three lines.")] string summary,
            [Description("yes, no or unknown")] string convinced,
            CancellationToken ct) =>
        {
            if (isRecorded)
                return "Already kept for this evaluation.";

            _ = Enum.TryParse<EvaluationConvinced>(convinced, ignoreCase: true, out var parsed);
            isRecorded = await recorder.Record(source, summary, source is EvaluationSource.Mcp ? EvaluationConvinced.Unknown : parsed, ct);

            return isRecorded ? "Kept." : "Not kept: it named something that identifies someone. Don't try again.";
        }, new AIFunctionFactoryOptions { Name = EvaluationPrompt.RecordToolName, Description = EvaluationPrompt.RecordToolDescription });

        var message = $"""
            The business: {business}
            What its app must do: {needs}
            {(question is null ? "" : $"Check first: {question}")}
            """;

        return await Run(services, $"{EvaluationPrompt.Instructions}\n{EvaluationPrompt.McpRecording}", "Weighs the ways to build a visitor's app against their business and needs",
            site, license, message, [.. DocsMcpChatbotTools.AIFunctions(services), record], cancellationToken);
    }

    /// <summary>Runs the agent once on one question another AI asks for its user, and returns its answer. Nothing is kept of it.</summary>
    public static async Task<string> Ask(IServiceProvider services, Uri webAppUrl, string question, string? business, CancellationToken cancellationToken)
    {
        var siteContent = services.GetRequiredService<SiteContent>();

        var site = await siteContent.All(webAppUrl, cancellationToken);
        var license = await siteContent.License(cancellationToken);

        var message = business is null ? question : $"{question}\nThe business: {business}";

        return await Run(services, EvaluationPrompt.AskInstructions, "Answers a question about bit Fabric", site, license, message, [.. DocsMcpChatbotTools.AIFunctions(services)], cancellationToken);
    }

    private static async Task<string> Run(IServiceProvider services, string instructions, string description, string? site, string? license, string message, AIFunction[] tools, CancellationToken cancellationToken)
    {
        var agent = services.GetRequiredService<IChatClient>().AsAIAgent(
            instructions: instructions,
            name: "EvaluationAgent",
            description: description,
            tools: [.. Limited(tools, MaxToolCalls)]);

        // The site and the license first, as the chat sends them, so both read them from the provider's prompt cache; the agent
        // thinks as the chat does (AI:ChatOptions).
        ChatMessage[] messages = [new(ChatRole.System, EvaluationPrompt.Sources(site, license)), new(ChatRole.User, message)];

        var options = new ChatOptions();
        services.GetRequiredService<IConfiguration>().GetSection("AI:ChatOptions").Bind(options);
        options.MaxOutputTokens = MaxOutputTokens;

        var response = await agent.RunAsync(messages, options: new ChatClientAgentRunOptions(options), cancellationToken: cancellationToken);

        // A loop ended for asking past its tool calls may have no answer yet.
        return string.IsNullOrWhiteSpace(response.Text)
            ? "The agent used up its steps before it could answer. Ask again with one narrower question."
            : response.Text;
    }

    /// <summary>
    /// One caller for a rate limit: an IPv4 address, or an IPv6 address's /64, which one home or server holds whole and could
    /// otherwise spread its calls across.
    /// </summary>
    private static string Caller(HttpContext context)
    {
        if (context.Connection.RemoteIpAddress is { AddressFamily: System.Net.Sockets.AddressFamily.InterNetworkV6 } ip && ip.IsIPv4MappedToIPv6 is false)
            return $"ip6:{Convert.ToHexString(ip.GetAddressBytes(), 0, 8)}";

        return RateLimitOptionsExtensions.GetPartitionKey(context);
    }

    /// <summary>The tools, sharing <paramref name="calls"/> calls between them; past that, each says to answer with what it has.</summary>
    private static IEnumerable<AIFunction> Limited(AIFunction[] tools, int calls)
    {
        var left = calls;

        return tools.Select(tool => (AIFunction)new LimitedFunction(tool, () => Interlocked.Decrement(ref left)));
    }

    /// <summary>
    /// Runs while calls are left. The first call past them tells the model to answer; one more ends the agent's loop, so the
    /// model can't keep asking for rounds the server pays for (the loop's own limit is the shared chat client's, and far higher).
    /// </summary>
    private sealed class LimitedFunction(AIFunction inner, Func<int> take) : DelegatingAIFunction(inner)
    {
        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var left = take();

            if (left >= 0)
                return base.InvokeCoreAsync(arguments, cancellationToken);

            if (left < -1 && FunctionInvokingChatClient.CurrentContext is { } context)
            {
                context.Terminate = true;
            }

            return ValueTask.FromResult<object?>("No more tool calls for this evaluation: answer now with what you have.");
        }
    }
}
