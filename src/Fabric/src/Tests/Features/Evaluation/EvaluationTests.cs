using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using Bit.BlazorUI;
using Bit.Fabric.Server.Api.Features.Evaluation;
using Bit.Fabric.Server.Api.Features.Evaluation.Models;
using Bit.Fabric.Shared.Features.Chatbot;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.AI;
using ZiggyCreatures.Caching.Fusion;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// The AI evaluation (bitfabric-internal/specs/home-page.md, "The AI evaluation"): the chat panel, opened from the home
/// page's fact-check band, hands the visitor's business and needs to the assistant, which reads every page of the site and
/// the license, answers, and keeps an anonymous summary of it. The model is stood in by <see cref="FakeEvaluator"/>, so these
/// run without a key.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public partial class EvaluationTests
{
    private const string FakeLicense = "FAKE LICENSE: free for one project, paid for more.";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnEvaluation_Should_ReadTheSiteAndTheLicense_AndKeepAnAnonymousSummary()
    {
        var model = new FakeEvaluator();
        var startedAt = DateTimeOffset.UtcNow;
        await using var server = await StartServer(model);

        var answer = await Evaluate(server, "A small bakery chain with three shops wants pre-orders and loyalty points on iPhone and Android. Fact-check it for me.");

        Assert.Contains(FakeEvaluator.Verdict, answer, "The model's answer is the panel's.");
        Assert.Contains("Evaluating bit Fabric for this visitor", model.Instructions, "It is told to evaluate.");
        Assert.Contains("Keycloak", model.Instructions, "It reads every page of the site: /features' words are there.");
        Assert.Contains(FakeLicense, model.Instructions, "It reads the license.");
        Assert.Contains("A small bakery chain", model.LastUserMessage);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var outcomes = await scope.ServiceProvider.GetRequiredService<AppDbContext>().EvaluationOutcomes.Where(o => o.Summary == FakeEvaluator.Summary && o.CreatedOn >= startedAt).ToListAsync(TestContext.CancellationToken);

        Assert.HasCount(1, outcomes, "An evaluation keeps one anonymous summary.");
        Assert.AreEqual((EvaluationSource.Chat, EvaluationConvinced.Yes), (outcomes[0].Source, outcomes[0].Convinced), "The visitor answers the verdict in the panel.");
    }

    [TestMethod]
    [DataRow("A two-person bakery chain wants pre-orders and loyalty points; worth starting with.", true)]
    [DataRow("Write to sara@example.com about the bakery.", false)]
    [DataRow("The bakery at +31 6 1234 5678 wants an app.", false)]
    [DataRow("See bloomflowers.nl for what they sell.", false)]
    [DataRow("They read bitfabric.co and were convinced.", true)]
    [DataRow("Contact sara@bitfabric.co about the bakery.", false)]
    [DataRow("The business at bloomflowers.biz needs online orders.", false)]
    [DataRow("Call 5551234 about the bakery.", false)]
    [DataRow("A shop on ASP.NET and Node.js today, 2,000 orders a month; worth starting with.", true)]
    public async Task ASummary_Should_BeKept_OnlyWhenItNamesNobody(string summary, bool kept)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        Assert.AreEqual(kept, await scope.ServiceProvider.GetRequiredService<EvaluationRecorder>().Record(EvaluationSource.Chat, summary, EvaluationConvinced.Yes, TestContext.CancellationToken));
    }

    /// <summary>Asks the way the chat panel does when the fact-check band opens it (See AppAiChat), through the hub it streams its answers from, and reads the answer to its end.</summary>
    private async Task<string> Evaluate(AppTestServer server, string question)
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

        var request = new BitAiRequest([message])
        {
            Options = new()
            {
                Extra = new Dictionary<string, object?>
                {
                    [AiChatProtocol.DeviceInfo] = "Windows 11, Edge",
                    [AiChatProtocol.TimeZoneId] = "UTC",
                    [AiChatProtocol.Evaluation] = "true"
                }
            }
        };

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
    /// The app with <paramref name="model"/> as its chat model, whatever key this machine has, and the license stood in. A key
    /// is configured so the assistant is registered, as on the site; the model it would reach is replaced.
    /// </summary>
    private async Task<AppTestServer> StartServer(IChatClient model)
    {
        var server = new AppTestServer();

        await server.Build(configureTestServices: services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IChatClient>(new ChatClientBuilder(model).UseFunctionInvocation().Build()));
            services.AddHttpClient(SiteContent.HttpClientName).AddHttpMessageHandler(() => new LicenseHandler());
        }, configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["AI:Anthropic:ChatApiKey"] = "stood-in";
        }).Start(TestContext.CancellationToken);

        // The distributed cache outlives a run: a test that read the real license an hour ago would otherwise hand it to this one.
        await server.ApiApp.Services.GetRequiredService<IFusionCache>().RemoveAsync($"SiteContent:{SiteContent.LicenseUrl}", token: TestContext.CancellationToken);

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
    /// The model, stood in: asked to evaluate, it keeps its summary with the record tool first, then answers with its verdict,
    /// as the instructions ask.
    /// </summary>
    private sealed class FakeEvaluator : IChatClient
    {
        public const string Summary = "A small bakery chain wants pre-orders and loyalty points on phones; worth starting with.";
        public const string Verdict = "Verdict: worth starting with.";

        public string Instructions { get; private set; } = "";
        public string LastUserMessage { get; private set; } = "";

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();

            if (list.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Any())
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Verdict)));

            Instructions = string.Join("\n", list.Where(m => m.Role == ChatRole.System).Select(m => m.Text)) + options?.Instructions;
            LastUserMessage = list.Last(m => m.Role == ChatRole.User).Text;

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("call-1", EvaluationPrompt.RecordToolName, new Dictionary<string, object?> { ["summary"] = Summary, ["convinced"] = "yes" })])));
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
