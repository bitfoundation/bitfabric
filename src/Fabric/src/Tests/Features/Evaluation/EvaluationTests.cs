using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Bit.BlazorUI;
using Bit.Fabric.Server.Api.Features.DocsMcp;
using Bit.Fabric.Server.Api.Features.Evaluation;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Tests.Features.DocsMcp;
using Bit.Fabric.Tests.Features.Growth;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ZiggyCreatures.Caching.Fusion;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// The AI evaluation (bitfabric-internal/specs/home-page.md, "The AI evaluation"): a customer's own AI calls
/// EvaluateBitFabric and AskBitFabric on /public-mcp with no sign-in and no project, and the chat panel, opened from the home
/// page's fact-check band, evaluates bit Fabric for the visitor. Each reads every page of the site and the license, answers,
/// and keeps the concerns it was about, anonymized, and nothing of its answer. The model is stood in by
/// <see cref="FakeEvaluator"/>, and every server /public-mcp reaches by <see cref="FakeBitPlatform"/>, so these run without a
/// key or the network.
/// </summary>
[TestClass]
public partial class EvaluationTests
{
    private const string FakeLicense = "FAKE LICENSE: free for one project, paid for more.";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheTwoTools_Should_BeListedOnPublicMcp_WithNoSignInAndNoProject()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(new FakeEvaluator("unused"), platform);
        await using var mcp = await Connect(server.AppServer);

        Assert.AreEqual("bitfabric-public", mcp.ServerInfo!.Name);
        Assert.Contains(EvaluationMcpTools.Instructions, mcp.ServerInstructions!, "An AI that connects learns it can evaluate bit Fabric with no project.");

        var tools = (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).ToArray();
        Assert.AreSequenceEqual(new[] { PublicMcp.EvaluateToolName, PublicMcp.AskToolName }, tools.Take(2).Select(tool => tool.Name).ToArray(), "Both come first.");
        Assert.Contains("SearchBitBlazorUI", tools.Select(tool => tool.Name).ToArray(), "Beside the documentation's tools.");

        foreach (var tool in tools.Take(2))
        {
            var annotations = tool.ProtocolTool.Annotations;
            Assert.IsNotNull(annotations, tool.Name);
            Assert.IsFalse(string.IsNullOrWhiteSpace(annotations.Title), $"{tool.Name} has a title.");
            Assert.IsTrue(annotations.ReadOnlyHint, $"{tool.Name} changes nothing the caller owns.");
            Assert.IsFalse(annotations.DestructiveHint, tool.Name);
            Assert.IsTrue(annotations.IdempotentHint, tool.Name);
            Assert.IsFalse(annotations.OpenWorldHint, $"{tool.Name} answers about bit Fabric alone.");
        }
    }

    [TestMethod]
    public async Task Evaluate_Should_AnswerTheConcerns_AndKeepOnlyThemAnonymized()
    {
        const string concerns = "Whether the app keeps running if the team stops paying; offline checkout for a chain of shops.";
        var model = new FakeEvaluator(concerns, language: "nl");
        var startedAt = DateTimeOffset.UtcNow;
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform);
        await using var mcp = await Connect(server.AppServer);

        var answer = await Call(mcp, PublicMcp.EvaluateToolName, new()
        {
            ["business"] = "A chain of 8 cafés and bakeries",
            ["needs"] = "Our own point of sale on Android and iPad that keeps selling offline",
            ["concerns"] = "What happens to the app if we stop paying"
        });

        Assert.AreEqual(FakeEvaluator.Answer, answer, "The agent's answer is the tool's.");
        Assert.Contains("Answering a customer's concerns about bit Fabric, for their own AI", model.Instructions, "It is told to answer the concerns for another AI.");
        Assert.Contains("give it no verdict, no recommendation and no pick", model.Instructions);
        Assert.Contains("Keycloak", model.Instructions, "It reads every page of the site: /features' words are there.");
        Assert.Contains(FakeLicense, model.Instructions, "It reads the license.");
        Assert.Contains("A chain of 8 cafés and bakeries", model.LastUserMessage);
        Assert.Contains("Its concerns: What happens to the app if we stop paying", model.LastUserMessage);
        Assert.AreEqual(EvaluationMcpTools.MaxOutputTokens, model.MaxOutputTokens, "Each answer is capped.");

        var kept = await Kept(server.AppServer, EvaluationSource.Evaluate, startedAt, concerns);
        Assert.HasCount(1, kept, "One evaluation keeps one record.");
        Assert.AreEqual((concerns, "nl"), (kept[0].Concerns, kept[0].Culture), "Only the concerns, in the language they were written in.");
    }

    [TestMethod]
    public async Task Ask_Should_AnswerAQuestion_AsOftenAsAsked_AndKeepOnlyItsConcern()
    {
        const string concern = "Whether an app that builds other apps with AI counts as a competing product.";
        var model = new FakeEvaluator(concern);
        var startedAt = DateTimeOffset.UtcNow;
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform);
        await using var mcp = await Connect(server.AppServer);

        var first = await Call(mcp, PublicMcp.AskToolName, new() { ["question"] = "Is an app that builds other apps with AI a competing product under the license?" });
        var challenge = await Call(mcp, PublicMcp.AskToolName, new()
        {
            ["question"] = "I don't think that holds: the license's definition reads wider. Check it again.",
            ["context"] = first
        });

        Assert.AreEqual(FakeEvaluator.Answer, first, "The agent's answer is the tool's.");
        Assert.AreEqual(FakeEvaluator.Answer, challenge, "It answers a challenge as well.");
        Assert.Contains("Answering a question about bit Fabric", model.Instructions, "It is told to answer a question, not to evaluate.");
        Assert.Contains("When it challenges an answer, check it again rather than defend it", model.Instructions);
        Assert.Contains(FakeLicense, model.Instructions, "It reads the license.");
        Assert.Contains("Check it again.", model.LastUserMessage);
        Assert.Contains($"What it depends on: {FakeEvaluator.Answer}", model.LastUserMessage, "The answer it challenges reaches the model.");

        var kept = await Kept(server.AppServer, EvaluationSource.Ask, startedAt, concern);
        Assert.HasCount(2, kept, "Each question keeps one record, of the concern behind it.");
        Assert.DoesNotContain(record => record.Concerns!.Contains("Check it again.") || record.Concerns.Contains(FakeEvaluator.Answer), await Kept(server.AppServer, EvaluationSource.Ask, startedAt),
            "Never the question or the answer.");

        var empty = await mcp.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?>(), cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(empty.IsError ?? false, "A call without a question reaches no model.");
        Assert.AreEqual(2, model.Calls);
    }

    [TestMethod]
    [DataRow(PublicMcp.EvaluateToolName)]
    [DataRow(PublicMcp.AskToolName)]
    public async Task AConcernThatNamesSomeone_Should_NotBeKept_ButStillBeAnswered(string tool)
    {
        const string concerns = "Write to sara@example.com about offline checkout.";
        var model = new FakeEvaluator(concerns);
        var startedAt = DateTimeOffset.UtcNow;
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform);
        await using var mcp = await Connect(server.AppServer);

        var answer = await Call(mcp, tool, tool is PublicMcp.EvaluateToolName
            ? new() { ["business"] = "A chain of cafés", ["needs"] = "A point of sale" }
            : new() { ["question"] = "Does a project work offline?" });

        Assert.AreEqual(FakeEvaluator.Answer, answer);
        Assert.IsEmpty(await Kept(server.AppServer, tool is PublicMcp.EvaluateToolName ? EvaluationSource.Evaluate : EvaluationSource.Ask, startedAt, concerns), "Concerns that hold an email address aren't kept.");
    }

    [TestMethod]
    public async Task TheTools_Should_RefusePastTheirLimits()
    {
        var model = new FakeEvaluator("Who owns the code.");
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform);
        await using var mcp = await Connect(server.AppServer);

        var tooLong = await mcp.CallToolAsync(PublicMcp.EvaluateToolName, new Dictionary<string, object?> { ["business"] = new string('a', EvaluationMcpTools.MaxArgumentLength + 1), ["needs"] = "An app" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(tooLong.IsError ?? false, "An argument is a few lines, never a page: nothing reaches the model.");
        Assert.AreEqual(0, model.Calls);

        for (var i = 0; i < EvaluationMcpTools.CallsPerHour; i++)
        {
            await Call(mcp, i % 2 is 0 ? PublicMcp.EvaluateToolName : PublicMcp.AskToolName, i % 2 is 0
                ? new() { ["business"] = "A chain of cafés", ["needs"] = "A point of sale" }
                : new() { ["question"] = "Who owns the code?" });
        }

        var refused = await mcp.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?> { ["question"] = "One more?" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(refused.IsError ?? false, "A caller gets its calls an hour, of either tool, and no more: each runs a model this server pays for.");
        Assert.Contains("calls this hour", Text(refused));
        await AssertLinksToTheSitesText(refused);
        Assert.AreEqual(EvaluationMcpTools.CallsPerHour, model.Calls);
    }

    [TestMethod]
    public async Task EveryCaller_Should_ShareTheDailyCap()
    {
        var model = new FakeEvaluator("Who owns the code.");
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform, configuration => configuration["EvaluationMcp:CallsPerDay"] = "2");
        await using var mcp = await Connect(server.AppServer);
        await using var other = await Connect(server.AppServer);
        var log = new ErrorLog();
        server.AppServer.ApiApp.Services.GetRequiredService<ILoggerFactory>().AddProvider(log);

        await Call(mcp, PublicMcp.AskToolName, new() { ["question"] = "Who owns the code?" });
        await Call(other, PublicMcp.AskToolName, new() { ["question"] = "Who owns the data?" });

        for (var i = 0; i < EvaluationMcpTools.CallsPerHour; i++)
        {
            var refused = await other.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?> { ["question"] = "Who owns the users?" }, cancellationToken: TestContext.CancellationToken);
            Assert.IsTrue(refused.IsError ?? false, "Every caller together gets the day's calls, and no more.");
            Assert.Contains("used up", Text(refused), $"Refusal {i + 1} names the day: a call the day refuses doesn't count in the hour.");
        }

        Assert.AreEqual(2, model.Calls);
        Assert.HasCount(1, log.Errors, "The team learns that the day is used up, once however many callers are refused.");
        Assert.Contains("used up", log.Errors.Single());
    }

    [TestMethod]
    public async Task WithoutAModel_EveryCall_Should_SaySo()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model: null, platform);
        await using var mcp = await Connect(server.AppServer);

        for (var i = 0; i <= EvaluationMcpTools.CallsPerHour; i++)
        {
            var refused = await mcp.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?> { ["question"] = "Who owns the code?" }, cancellationToken: TestContext.CancellationToken);
            Assert.IsTrue(refused.IsError ?? false);
            Assert.Contains("isn't available here", Text(refused), $"Call {i + 1} ran no model, so it doesn't count in the hour.");
        }
    }

    [TestMethod]
    public async Task ARunWithoutAnAnswer_Should_BeAnError_WithTheSitesTextInstead()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(new ScriptedModel(_ => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "")))), platform);
        await using var mcp = await Connect(server.AppServer);

        var unanswered = await mcp.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?> { ["question"] = "Who owns the code?" }, cancellationToken: TestContext.CancellationToken);

        Assert.IsTrue(unanswered.IsError ?? false, "The asking AI must not pass this on as bit Fabric's answer.");
        await AssertLinksToTheSitesText(unanswered);
    }

    [TestMethod]
    public async Task ARunTheModelNeverAnswers_Should_EndAtItsLimit()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var asked = new TaskCompletionSource();
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(new ScriptedModel(async cancellationToken =>
        {
            asked.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new UnreachableException();
        }), platform, configureServices: services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock)));
        await using var mcp = await Connect(server.AppServer);

        var call = mcp.CallToolAsync(PublicMcp.AskToolName, new Dictionary<string, object?> { ["question"] = "Who owns the code?" }, cancellationToken: TestContext.CancellationToken).AsTask();
        await asked.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(124)); // Cloudflare ends a response that is silent for 125.

        var ended = await call.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsTrue(ended.IsError ?? false, "The caller learns that there is no answer.");
        Assert.Contains("couldn't be finished", Text(ended));
    }

    /// <summary>The share of the site read from the provider's cache is what an evaluation's cost depends on. DoNotParallelize: see <see cref="MetricRecorder"/>.</summary>
    [TestMethod, DoNotParallelize]
    public async Task ARunsUsage_Should_BeRecorded_WithItsCachedAndReasoningTokens()
    {
        const string tokenUsage = "gen_ai.client.token.usage";
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(new ScriptedModel(_ => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "The code is the team's."))
        {
            Usage = new() { InputTokenCount = 62_000, CachedInputTokenCount = 60_000, OutputTokenCount = 700, ReasoningTokenCount = 300 }
        })), platform);
        await using var mcp = await Connect(server.AppServer);
        using var metrics = new MetricRecorder(tokenUsage);

        await Call(mcp, PublicMcp.AskToolName, new() { ["question"] = "Who owns the code?" });

        var model = server.AppServer.ApiApp.Configuration["AI:Anthropic:ChatModel"];
        foreach (var type in new[] { "input_text", "input_cached", "output_text", "output_reasoning" })
        {
            Assert.AreEqual(1, metrics.Count(tokenUsage, ("gen_ai.agent.name", "EvaluationAgent"), ("gen_ai.request.model", model), ("gen_ai.token.type", type)), $"{type} is recorded once.");
        }
    }

    /// <summary>A model that never stops asking for tools still gets only a few rounds past the call's tool calls.</summary>
    [TestMethod]
    public async Task AnEvaluation_Should_StopAModelThatKeepsCallingTools()
    {
        var model = new GreedyModel();
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(model, platform);
        await using var mcp = await Connect(server.AppServer);

        var answer = await Call(mcp, PublicMcp.EvaluateToolName, new() { ["business"] = "A chain of cafés", ["needs"] = "A point of sale" });

        Assert.IsLessThanOrEqualTo(EvaluationMcpTools.MaxToolCalls + 2, model.Rounds, "Each round past the tool calls is a request the server pays for.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(answer), "The caller still gets an answer.");
    }

    /// <summary>DoNotParallelize: see <see cref="MetricRecorder"/>.</summary>
    [TestMethod, DoNotParallelize]
    public async Task TheUsageOfTheChatAndTheTools_Should_NameTheProviderTheModelRunsOn()
    {
        const string tokenUsage = "gen_ai.client.token.usage";
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(new ScriptedModel(_ => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "The code is the team's."))
        {
            Usage = new() { InputTokenCount = 62_000, CachedInputTokenCount = 60_000, OutputTokenCount = 700 }
        })), platform);
        await using var mcp = await Connect(server.AppServer);
        using var metrics = new MetricRecorder(tokenUsage);

        await Chat(server.AppServer, "Who owns the code?", evaluation: false);
        await Call(mcp, PublicMcp.AskToolName, new() { ["question"] = "Who owns the code?" });

        foreach (var agent in new[] { "SupportAgent", "EvaluationAgent" })
        {
            Assert.AreEqual(1, metrics.Count(tokenUsage, ("gen_ai.agent.name", agent), ("gen_ai.provider.name", "anthropic"), ("gen_ai.token.type", "input_cached")), $"The usage of {agent}, whose model runs on Anthropic's api, is found under its provider.");
        }
    }

    [TestMethod]
    public async Task AnEvaluationInTheChat_Should_ReadTheSiteAndTheLicense_AndKeepItsConcerns()
    {
        const string concerns = "Whether their own AI can keep a bakery's pre-orders and loyalty points running without a developer.";
        var model = new FakeEvaluator(concerns);
        var startedAt = DateTimeOffset.UtcNow;
        await using var server = await StartServer(model);

        var answer = await Chat(server.AppServer, "A small bakery chain with three shops wants pre-orders and loyalty points on iPhone and Android. Fact-check it for me.", evaluation: true);

        Assert.Contains(FakeEvaluator.Answer, answer, "The model's answer is the panel's.");
        Assert.Contains("Evaluating bit Fabric for this visitor", model.Instructions, "It is told to evaluate.");
        Assert.Contains("Start from what worries them about that choice", model.Instructions, "Around the visitor's concerns.");
        Assert.Contains("Keycloak", model.Instructions, "It reads every page of the site: /features' words are there.");
        Assert.Contains(FakeLicense, model.Instructions, "It reads the license.");
        Assert.Contains("A small bakery chain", model.LastUserMessage);

        var kept = await Kept(server.AppServer, EvaluationSource.Chat, startedAt, concerns);
        Assert.HasCount(1, kept, "An evaluation keeps its concerns once.");
        Assert.AreEqual("en", kept[0].Culture);
    }

    [TestMethod]
    public async Task ANormalChat_Should_KeepNoConcerns()
    {
        const string concerns = "Whether a normal chat's concerns are ever kept.";
        var model = new FakeEvaluator(concerns);
        var startedAt = DateTimeOffset.UtcNow;
        await using var server = await StartServer(model);

        var answer = await Chat(server.AppServer, "What does a project come with?", evaluation: false);

        Assert.Contains(FakeEvaluator.Answer, answer);
        Assert.DoesNotContain("Evaluating bit Fabric for this visitor", model.Instructions, "Only a chat opened from the fact-check band evaluates.");
        Assert.IsEmpty(await Kept(server.AppServer, EvaluationSource.Chat, startedAt, concerns), "Nothing of a normal chat is kept, even when the model asks to.");
    }

    [TestMethod]
    [DataRow("Whether two shops can keep pre-orders and loyalty points without a developer.", true)]
    [DataRow("Write to sara@example.com about the bakery.", false)]
    [DataRow("The bakery at +31 6 1234 5678 wants an app.", false)]
    [DataRow("See bloomflowers.nl for what they sell.", false)]
    [DataRow("Whether what bitfabric.co says about ownership holds.", true)]
    [DataRow("Contact sara@bitfabric.co about the bakery.", false)]
    [DataRow("The business at bloomflowers.biz needs online orders.", false)]
    [DataRow("Call 5551234 about the bakery.", false)]
    [DataRow("Call ۰۹۱۲ ۰۰۰ ۰۰۰۰ about the bakery.", false)]
    [DataRow("Call ٠١٠ ٠٠٠٠ ٠٠٠٠ about the bakery.", false)]
    [DataRow("A shop with ۲۰۰۰ orders a month: whether it can move.", true)]
    [DataRow("A shop on ASP.NET and Node.js today, 2,000 orders a month: whether it can move.", true)]
    public async Task Concerns_Should_BeKept_OnlyWhenTheyNameNobody(string concerns, bool kept)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        Assert.AreEqual(kept, await scope.ServiceProvider.GetRequiredService<EvaluationRecorder>().Record(EvaluationSource.Ask, concerns, culture: null, TestContext.CancellationToken));
    }

    /// <summary>What was kept from <paramref name="source"/> since <paramref name="startedAt"/>, of <paramref name="concerns"/> alone when given.</summary>
    private async Task<List<EvaluationConcern>> Kept(AppTestServer server, EvaluationSource source, DateTimeOffset startedAt, string? concerns = null)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EvaluationConcerns
            .Where(record => record.Source == source && record.CreatedOn >= startedAt && (concerns == null || record.Concerns == concerns))
            .ToListAsync(TestContext.CancellationToken);
    }

    private async Task<string> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments, cancellationToken: TestContext.CancellationToken);

        var text = Text(result);
        Assert.AreNotEqual(true, result.IsError, text);

        return text;
    }

    private static string Text(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    /// <summary>A refusal sends the asking AI to every page of the site in one file, so the address in it has to answer with them.</summary>
    private async Task AssertLinksToTheSitesText(CallToolResult refused)
    {
        var address = SitesText().Match(Text(refused)).Value;
        Assert.AreNotEqual("", address, $"\"{Text(refused)}\" links to the site.");

        using var httpClient = new HttpClient();
        using var response = await httpClient.GetAsync(address, TestContext.CancellationToken);
        Assert.AreEqual((HttpStatusCode.OK, "text/plain"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType), $"{address} answers with the site's text.");
        Assert.Contains("Keycloak", await response.Content.ReadAsStringAsync(TestContext.CancellationToken), "/features' words are there.");
    }

    [GeneratedRegex(@"https?://\S+/llms-full\.txt")]
    private static partial Regex SitesText();

    /// <summary>Connects the way a customer's own AI does: to /public-mcp, with no sign-in and no project.</summary>
    private async Task<McpClient> Connect(AppTestServer server)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(server.ApiAppAddress, PublicMcp.Path.TrimStart('/')),
            TransportMode = HttpTransportMode.StreamableHttp
        });

        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.CancellationToken);
    }

    /// <summary>Asks the way the chat panel does (See AppAiChat), through the hub it streams its answers from, and reads the answer to its end.</summary>
    private async Task<string> Chat(AppTestServer server, string question, bool evaluation)
    {
        var origin = server.WebAppAddress.GetLeftPart(UriPartial.Authority);

        await using var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.ApiAppAddress, $"app-hub?origin={Uri.EscapeDataString(origin)}"), options =>
            {
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
            })
            .Build();

        var transport = new BitAiSignalRTransport(hubConnection);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));

        var message = new BitAiMessage(BitAiRole.User);
        message.AddPart(new BitAiTextPart(question));

        var extra = new Dictionary<string, object?>
        {
            [AiChatProtocol.DeviceInfo] = "Windows 11, Edge",
            [AiChatProtocol.TimeZoneId] = "UTC"
        };

        if (evaluation)
        {
            extra[AiChatProtocol.Evaluation] = "true";
        }

        var request = new BitAiRequest([message]) { Options = new() { Extra = extra } };

        var text = new StringBuilder();
        BitAiError? error = null;

        await foreach (var evt in transport.StreamAsync(request, timeout.Token))
        {
            switch (evt)
            {
                case BitAiTextDeltaEvent delta:
                    text.Append(delta.Delta);
                    break;
                case BitAiErrorEvent failure:
                    error = failure.Error;
                    break;
            }
        }

        Assert.IsNull(error, $"The assistant's answer failed: {error?.Message}");

        return text.ToString();
    }

    /// <summary>
    /// The app, with the landing page beside it, whose pages the site content reads. <paramref name="model"/> is its chat
    /// model, whatever key this machine has, or it has none; the license is stood in and, when given, so is everything
    /// /public-mcp reaches, by <paramref name="platform"/>. A key is configured so the assistant is registered, as on the
    /// site; the model it would reach is replaced.
    /// </summary>
    private async Task<LandingTestServer> StartServer(IChatClient? model, FakeBitPlatform? platform = null, Action<Microsoft.Extensions.Configuration.ConfigurationManager>? configure = null, Action<IServiceCollection>? configureServices = null)
    {
        if (platform is not null)
        {
            await platform.Start(TestContext.CancellationToken);
        }

        var server = new LandingTestServer();

        await server.Build(configureTestAppServices: services =>
        {
            services.RemoveAll<IChatClient>();
            if (model is not null)
            {
                services.AddSingleton(new ChatClientBuilder(model).UseFunctionInvocation().Build());
            }
            services.AddHttpClient(SiteContent.HttpClientName).AddHttpMessageHandler(() => new LicenseHandler());

            if (platform is not null)
            {
                services.AddHttpClient(DocsMcpHttp.ClientName).AddHttpMessageHandler(() => new FakeBitPlatform.Handler(platform));
            }

            configureServices?.Invoke(services);
        }, configureTestAppConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["AI:Anthropic:ChatApiKey"] = "stood-in";
            configure?.Invoke(configuration);
        }).Start(TestContext.CancellationToken);

        // The distributed cache outlives a run: a test that read the real license an hour ago would otherwise hand it to this one.
        await server.AppServer.ApiApp.Services.GetRequiredService<IFusionCache>().RemoveAsync($"SiteContent:{SiteContent.LicenseUrl}", token: TestContext.CancellationToken);

        return server;
    }

    /// <summary>The license from GitHub, stood in; every other address the site content reads goes through.</summary>
    private sealed class LicenseHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.ToString() == SiteContent.LicenseUrl)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FakeLicense) });

            return base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>
    /// The model, stood in: asked a question, it keeps <paramref name="concerns"/> with the record tool first, in
    /// <paramref name="language"/> when given, then answers, as the instructions ask.
    /// </summary>
    private sealed class FakeEvaluator(string concerns, string? language = null) : IChatClient
    {
        public const string Answer = "Each concern, answered with the page or the code it rests on.";

        public string Instructions { get; private set; } = "";
        public string LastUserMessage { get; private set; } = "";
        public int? MaxOutputTokens { get; private set; }
        public int Calls { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();

            if (list.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Any())
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Answer)));

            Calls++;
            Instructions = string.Join("\n", list.Where(m => m.Role == ChatRole.System).Select(m => m.Text)) + options?.Instructions;
            LastUserMessage = list.Last(m => m.Role == ChatRole.User).Text;
            MaxOutputTokens = options?.MaxOutputTokens;

            var arguments = new Dictionary<string, object?> { ["concerns"] = concerns };
            if (language is not null)
            {
                arguments["language"] = language;
            }

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent($"call-{Calls}", EvaluationPrompt.RecordToolName, arguments)])));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    /// <summary>Answers every round with <paramref name="answer"/>.</summary>
    private sealed class ScriptedModel(Func<CancellationToken, Task<ChatResponse>> answer) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => answer(cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in (await answer(cancellationToken)).ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    /// <summary>The errors the two tools log, from when it is added to the server's loggers on.</summary>
    private sealed class ErrorLog : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Errors { get; } = [];

        public ILogger CreateLogger(string categoryName)
            => categoryName == typeof(EvaluationMcpTools).FullName ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Errors.Enqueue(formatter(state, exception));

        public void Dispose() { }
    }

    /// <summary>Asks for the record tool every round, whatever it is told, with a word of answer each time.</summary>
    private sealed class GreedyModel : IChatClient
    {
        public int Rounds { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Rounds++;

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new TextContent($"Checking ({Rounds})."), new FunctionCallContent($"call-{Rounds}", EvaluationPrompt.RecordToolName, new Dictionary<string, object?> { ["concerns"] = "Who owns the code." })])));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
