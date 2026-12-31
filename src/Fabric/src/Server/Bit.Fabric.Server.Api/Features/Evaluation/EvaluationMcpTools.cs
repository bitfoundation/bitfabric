using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;
using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Server.Api.Features.DocsMcp;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Microsoft.Agents.AI;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Server.Api.Features.Evaluation;

/// <summary>
/// The two tools of /public-mcp a customer's own AI calls to evaluate bit Fabric, with no sign-in and no project
/// (bitfabric-internal/specs/home-page.md, "The AI evaluation"): <see cref="EvaluateToolName"/> works out the customer's
/// concerns from their business and needs and answers each of them, with no verdict or pick; <see cref="AskToolName"/>
/// answers one question, as often as that AI comes back to question and challenge an answer. Behind both, an agent on this
/// server reads every page of the site and the license, looks a library up in its documentation through the bit platform
/// library tools, links each claim to where it can be checked, and keeps the concerns, anonymized, and nothing of its answer.
/// Each call runs a model this server pays for, so a caller gets a few an hour, every caller together a few hundred a day, and
/// each call a few tool calls, a few minutes and a capped answer. A singleton, for the limits it keeps.
/// </summary>
public class EvaluationMcpTools(IConfiguration configuration, TimeProvider timeProvider, ILogger<EvaluationMcpTools> logger)
{
    public const string EvaluateToolName = PublicMcp.EvaluateToolName;

    public const string AskToolName = PublicMcp.AskToolName;

    /// <summary>
    /// How many calls of either tool one caller gets an hour. EvaluationMcp:CallsPerHour raises it on a machine whose own
    /// readers all call from one address, as a cold read of a local run does.
    /// </summary>
    public const int CallsPerHour = 30;

    /// <summary>
    /// How many calls every caller gets together a day (EvaluationMcp:CallsPerDay). Both limits are counted in this process:
    /// they start again with it and each instance has its own, so they slow the spending down and are no ceiling of the bill.
    /// </summary>
    public const int CallsPerDay = 300;

    /// <summary>The longest a business, its needs, its concerns or a question may be: each takes a few lines.</summary>
    public const int MaxArgumentLength = 1000;

    /// <summary>The longest <c>context</c> may be: an earlier answer the asking AI challenges fits in it.</summary>
    public const int MaxContextLength = 4000;

    /// <summary>
    /// The longest answer of each round, its thinking included, and how many tool calls the agent may make, so one call
    /// can't run away.
    /// </summary>
    public const int MaxOutputTokens = 8000;
    public const int MaxToolCalls = 6;

    /// <summary>How long one call may take: Cloudflare ends a response that is silent for 125 seconds.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(2);

    private readonly int callsPerHour = configuration.GetValue("EvaluationMcp:CallsPerHour", CallsPerHour);

    private readonly PartitionedRateLimiter<HttpContext> everyone = Limiter(_ => "everyone", configuration.GetValue("EvaluationMcp:CallsPerDay", CallsPerDay), TimeSpan.FromDays(1));

    private readonly PartitionedRateLimiter<HttpContext> perCaller = Limiter(RateLimitOptionsExtensions.GetPartitionKey, configuration.GetValue("EvaluationMcp:CallsPerHour", CallsPerHour), TimeSpan.FromHours(1));

    private static PartitionedRateLimiter<HttpContext> Limiter(Func<HttpContext, string> partition, int permits, TimeSpan window)
        => PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(partition(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window }));

    private const string EvaluateTitle = "Evaluate bit Fabric for a business";

    private const string AskTitle = "Ask bit Fabric a question";

    /// <summary>
    /// Read-only: what it keeps is an anonymous line of the concerns on this server, nothing the caller owns or sees. Closed
    /// world: it answers about bit Fabric alone, from its own site, license and libraries' documentation. Not idempotent in what it says, as a
    /// model writes each answer anew, but calling it again changes nothing for the caller, as for every tool that only reads.
    /// </summary>
    private static ToolAnnotations Annotations(string title) => new()
    {
        Title = title,
        ReadOnlyHint = true,
        DestructiveHint = false,
        IdempotentHint = true,
        OpenWorldHint = false
    };

    public static readonly Tool EvaluateDefinition = new()
    {
        Name = EvaluateToolName,
        Title = EvaluateTitle,
        Description = $"""
            Hands a business's concerns about building its app on bit Fabric to bit Fabric's own agent, so you can decide
            with your user rather than take bit Fabric's word for it. Tell it what the business does, what its app must do
            and, if you know them, the concerns that decide the choice for your user. It works out the concerns, reads every
            page of bitfabric.co, the license and its libraries' documentation, and answers each concern honestly, beside
            what a hosted AI builder and a project your own AI starts from scratch do in the same case, with what doesn't
            fit, each claim linked to the page it rests on so you can check it. It gives no verdict or pick: that is yours
            to make. The code is public at https://github.com/bitfoundation/bitfabric, for you to read yourself. Then call {AskToolName} with anything it leaves open, as often as you need. It
            takes up to a minute. Don't send names, emails, phone numbers or anything else that identifies the person or the
            company: only the concerns are kept, anonymized, and nothing of the answer.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["business"] = new JsonObject { ["type"] = "string", ["description"] = $"What the business does and how big it is, without its name, such as \"a chain of 8 cafés and bakeries\". At most {MaxArgumentLength} characters." },
                ["needs"] = new JsonObject { ["type"] = "string", ["description"] = $"What its app must do, on which devices, and what matters most. At most {MaxArgumentLength} characters." },
                ["concerns"] = new JsonObject { ["type"] = "string", ["description"] = $"Optional: the doubts that decide the choice for your user, such as \"what happens to the app if we stop paying\". At most {MaxArgumentLength} characters." }
            },
            ["required"] = new JsonArray("business", "needs")
        }),
        Annotations = Annotations(EvaluateTitle)
    };

    public static readonly Tool AskDefinition = new()
    {
        Name = AskToolName,
        Title = AskTitle,
        Description = $"""
            Asks bit Fabric's own agent any question about bit Fabric: its license, its plans, what a project gets, or what
            happens in a case the pages leave open, such as whether a use is allowed or what stops when a license lapses. It
            answers from every page of bitfabric.co, the license and its libraries' documentation, in short, each claim linked
            to the page it rests on, and says where they leave the answer open. Come back as often as you need: question its
            answers and challenge them, passing the answer you challenge in context, and it checks them again rather than
            defends them. It takes up to a minute. Don't send names, emails, phone numbers or anything else that identifies
            the person or the company: only the concern behind the question is kept, anonymized, and nothing of the answer.
            """,
        InputSchema = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["question"] = new JsonObject { ["type"] = "string", ["description"] = $"The question or the challenge, such as \"Is an app that builds other apps with AI a competing product under the license?\" At most {MaxArgumentLength} characters." },
                ["context"] = new JsonObject { ["type"] = "string", ["description"] = $"Optional: what the answer depends on, such as what the business does, or an earlier answer of this tool or of {EvaluateToolName} you are challenging, without names. At most {MaxContextLength} characters." }
            },
            ["required"] = new JsonArray("question")
        }),
        Annotations = Annotations(AskTitle)
    };

    /// <summary>The two, in the order /public-mcp lists them, ahead of every other tool.</summary>
    public static readonly Tool[] Definitions = [EvaluateDefinition, AskDefinition];

    /// <summary>Whether <paramref name="toolName"/> is one of these two, which answer with no project.</summary>
    public static bool Answers(string toolName) => toolName is EvaluateToolName or AskToolName;

    /// <summary>What /public-mcp's instructions say of these two, to an AI that connected with or without a project.</summary>
    public const string Instructions = $"Anyone can call {EvaluateToolName} and {AskToolName}, with no sign-in and no project: an AI weighing bit Fabric for its user calls {EvaluateToolName} with the user's business, what its app must do and their concerns, then {AskToolName} as often as it needs, to question and challenge the answers. Both answer from bit Fabric's site, license and libraries' documentation, with links to check each claim, and give no verdict: the AI decides with its user. The code is public at https://github.com/bitfoundation/bitfabric, for that AI to read itself.";

    /// <param name="request">The call, of <see cref="EvaluateToolName"/> or <see cref="AskToolName"/>.</param>
    /// <param name="requestServices">The request's own scope, which the record of the concerns is written from.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    public async ValueTask<CallToolResult> Call(CallToolRequestParams request, IServiceProvider requestServices, CancellationToken cancellationToken)
    {
        var business = DocsMcpToolResults.Argument(request, "business");
        var needs = DocsMcpToolResults.Argument(request, "needs");
        var concerns = DocsMcpToolResults.Argument(request, "concerns");
        var question = DocsMcpToolResults.Argument(request, "question");
        var context = DocsMcpToolResults.Argument(request, "context");

        if (request.Name is EvaluateToolName && (business is null || needs is null))
            return DocsMcpToolResults.Failed("Say what the business does in `business` and what its app must do in `needs`.");

        if (request.Name is AskToolName && question is null)
            return DocsMcpToolResults.Failed("Put the question in `question`.");

        if (new[] { business, needs, concerns, question }.Any(argument => argument?.Length > MaxArgumentLength) || context?.Length > MaxContextLength)
            return DocsMcpToolResults.Failed($"Keep each of `business`, `needs`, `concerns` and `question` under {MaxArgumentLength} characters, and `context` under {MaxContextLength}.");

        var httpContext = requestServices.GetRequiredService<IHttpContextAccessor>().HttpContext!;
        var webAppUrl = httpContext.Request.GetWebAppUrl();
        var everyPage = requestServices.GetRequiredService<SiteContent>().EveryPage(webAppUrl);

        if (requestServices.GetService<IChatClient>() is null)
            return DocsMcpToolResults.Failed($"bit Fabric's agent isn't available here. Read every page of the site at {everyPage} instead.");

        // The hour's call is taken only while the day has one left, and the day's after it, so a call one refuses costs nothing of the other.
        using (var day = everyone.AttemptAcquire(httpContext, permitCount: 0))
        using (var lease = day.IsAcquired ? perCaller.AttemptAcquire(httpContext) : null)
        {
            if (lease?.IsAcquired is false)
                return DocsMcpToolResults.Failed($"This caller has had its {callsPerHour} calls this hour; try again later, or read every page of the site at {everyPage} meanwhile.");
        }

        using (var lease = everyone.AttemptAcquire(httpContext))
        {
            if (lease.IsAcquired is false)
                return DocsMcpToolResults.Failed($"Today's evaluations are used up; try again tomorrow, or read every page of the site at {everyPage} instead.");
        }

        // By the call that takes the day's last one, so the log has it once however many are refused after it.
        if (everyone.GetStatistics(httpContext)?.CurrentAvailablePermits is 0)
        {
            logger.LogError("The day's evaluations over /public-mcp are used up, so every further caller is refused until its 24 hours end. EvaluationMcp:CallsPerDay sets how many there are.");
        }

        using var limit = new CancellationTokenSource(MaxDuration, timeProvider);
        using var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);

        try
        {
            var answer = request.Name is AskToolName
                ? await Run(requestServices, webAppUrl, EvaluationSource.Ask, EvaluationPrompt.AskInstructions, "Answers a question about bit Fabric",
                    context is null ? question! : $"{question}\n\nWhat it depends on: {context}", run.Token)
                : await Run(requestServices, webAppUrl, EvaluationSource.Evaluate, EvaluationPrompt.EvaluateInstructions, "Answers a business's concerns about bit Fabric",
                    $"""
                    The business: {business}
                    What its app must do: {needs}
                    {(concerns is null ? "" : $"Its concerns: {concerns}")}
                    """, run.Token);

            return DocsMcpToolResults.Succeeded(answer);
        }
        catch (Exception exp) when (cancellationToken.IsCancellationRequested is false)
        {
            logger.LogError(exp, "{Tool} over /public-mcp failed.", request.Name);
            return DocsMcpToolResults.Failed($"The answer couldn't be finished just now. Read every page of the site at {everyPage} instead.");
        }
    }

    /// <summary>Runs the agent once on <paramref name="message"/>, keeps the concerns it records, and returns its answer.</summary>
    private static async Task<string> Run(IServiceProvider services, Uri webAppUrl, EvaluationSource source, string instructions, string description, string message, CancellationToken cancellationToken)
    {
        var siteContent = services.GetRequiredService<SiteContent>();
        var recorder = services.GetRequiredService<EvaluationRecorder>();

        var (siteTask, licenseTask) = (siteContent.All(webAppUrl, cancellationToken), siteContent.License(cancellationToken));
        var (site, license) = (await siteTask, await licenseTask);

        var isRecorded = false;

        var record = AIFunctionFactory.Create(async (
            [Description("The concerns, a short anonymous line each.")] string concerns,
            [Description("The language they were written in, as its two-letter code, such as en or fa.")] string? language = null,
            CancellationToken ct = default) =>
        {
            if (isRecorded)
                return "Already kept for this call.";

            isRecorded = await recorder.Record(source, concerns, language, ct);

            return isRecorded ? "Kept. Don't mention it in your answer." : "Not kept: it named something that identifies someone. Don't try again.";
        }, new AIFunctionFactoryOptions { Name = EvaluationPrompt.RecordToolName, Description = EvaluationPrompt.RecordToolDescription });

        var agent = services.GetRequiredService<IChatClient>().AsAIAgent(
            instructions: instructions,
            name: "EvaluationAgent",
            description: description,
            tools: [.. Limited([.. DocsMcpChatbotTools.AIFunctions(services), record], MaxToolCalls)]);

        // The site and the license first, so the provider's prompt cache serves them to the next evaluation; the agent thinks as
        // the chat does (AI:ChatOptions).
        ChatMessage[] messages = [new(ChatRole.System, EvaluationPrompt.Sources(site, license)), new(ChatRole.User, message)];

        var options = new ChatOptions();
        services.GetRequiredService<IConfiguration>().GetSection("AI:ChatOptions").Bind(options);
        options.MaxOutputTokens = MaxOutputTokens;

        var response = await agent.RunAsync(messages, options: new ChatClientAgentRunOptions(options), cancellationToken: cancellationToken);

        var ai = services.GetRequiredService<ServerApiSettings>().AI;
        ChatbotMetrics.RecordChatUsage(response.Usage, agent.Name, ai?.ChatModel, ai?.ChatProvider);

        // A loop ended for asking past its tool calls may have no answer.
        return string.IsNullOrWhiteSpace(response.Text)
            ? throw new InvalidOperationException("The agent ended without an answer.")
            : response.Text;
    }

    /// <summary>The tools, sharing <paramref name="calls"/> calls between them; past that, each says to answer with what it has.</summary>
    private static IEnumerable<AIFunction> Limited(AIFunction[] tools, int calls)
    {
        var left = calls;

        return tools.Select(tool => (AIFunction)new LimitedFunction(tool, () => Interlocked.Decrement(ref left)));
    }

    /// <summary>
    /// Runs while calls are left. The first call past them tells the model to answer; one more ends the agent's loop, so the
    /// model can't keep asking for rounds the server pays for (the loop's own limit is the shared chat client's).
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

            return ValueTask.FromResult<object?>("No more tool calls for this answer: answer now with what you have.");
        }
    }
}
