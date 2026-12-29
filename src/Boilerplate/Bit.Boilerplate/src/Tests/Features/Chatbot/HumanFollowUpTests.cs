using Hangfire;
using Hangfire.States;
using FluentEmail.Core;
using FluentEmail.Core.Models;
using FluentEmail.Core.Interfaces;
using Microsoft.Extensions.AI;
using System.Collections.Concurrent;
using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Server.Api.Infrastructure.Services;
using static Boilerplate.Tests.Features.Chatbot.TestAiChatPanel;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>A person's request for a human, made in the AI chat when it couldn't help (See HumanFollowUpCard).</summary>
[TestClass]
public class HumanFollowUpTests
{
    private const string TeamsAddress = "team@contoso.test";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A request reaches the team by email, with what the person or the model wrote encoded, and Reply writes to the person.
    /// A visitor has to leave a way to reach them, and an address with a typing mistake still gets to the team; a signed-in
    /// user's own email is used rather than the one the request names. While the chat is off, no request is taken.
    /// </summary>
    [TestMethod]
    public async Task ARequestReachesTheTeam()
    {
        var sender = new RecordingSender();
        await using var server = await StartServer(sender);

        await using (var visitor = server.CreateAppClient())
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => Request(visitor, email: null));

            await Request(visitor, "jane@contoso.test", "The export <script>alert(1)</script> fails.");

            var email = await sender.WaitForEmailAbout("jane@contoso.test", TestContext.CancellationToken);
            Assert.AreEqual(TeamsAddress, email.ToAddresses.Single().EmailAddress);
            Assert.AreEqual("jane@contoso.test", email.ReplyToAddresses.Single().EmailAddress, "Whoever presses Reply writes to the address no one reads.");
            Assert.Contains("The export &lt;script&gt;alert(1)&lt;/script&gt; fails.", email.Body);
            Assert.Contains("nobody has checked", email.Body, "The team takes what was typed for an account's own details.");

            await Request(visitor, "jane doe@contoso.test");

            Assert.IsEmpty((await sender.WaitForEmailAbout("jane doe@contoso.test", TestContext.CancellationToken)).ReplyToAddresses);
        }

        await using (var user = server.CreateAppClient())
        {
            var (account, _) = await TestAccountUtils.CreateAndSignIn(user, TestContext.CancellationToken);

            await Request(user, "someone-else@contoso.test");

            var email = await sender.WaitForEmailAbout(account, TestContext.CancellationToken);
            Assert.DoesNotContain("someone-else@contoso.test", email.Body);
            Assert.Contains("are their account's", email.Body);
        }
    }

    [TestMethod]
    public async Task ARequest_IsRefused_WhileTheChatIsOff()
    {
        await using var server = await StartServer(new(), configuration => configuration["FeatureSwitches:AiChat"] = "Off");
        await using var visitor = server.CreateAppClient();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Request(visitor, "jane@contoso.test"));
    }

    /// <summary>Nothing but its job keeps a request, so one whose email never went stays there to be sent again.</summary>
    [TestMethod]
    public async Task ARequest_WhoseEmailKeepsFailing_StaysWithTheJobs()
    {
        await using var server = await StartServer(new() { Fails = true });
        await using var visitor = server.CreateAppClient();
        await Request(visitor, "jane@contoso.test");

        var job = await WaitForState(server, ScheduledState.StateName);

        // Its last attempt, now rather than after the wait before each one.
        var storage = server.ApiApp.Services.GetRequiredService<JobStorage>();
        using (var connection = storage.GetConnection())
        {
            connection.SetJobParameter(job.Id, "RetryCount", "1000");
        }
        new BackgroundJobClient(storage).Requeue(job.Id);

        job = await WaitForState(server, FailedState.StateName, DeletedState.StateName);

        Assert.AreEqual(FailedState.StateName, job.State, "The only copy of the person's request is deleted.");
    }

    /// <summary>With no address to send a request to, the model hears that nobody takes it, rather than show a form for it.</summary>
    [TestMethod]
    [DataRow(TeamsAddress, true)]
    [DataRow("", false)]
    public async Task TheFormIsShown_OnlyWhenARequestReachesSomeone(string address, bool shown)
    {
        var chatClient = new TestChatClient
        {
            StreamingUpdates = (call, _) => call is 0
                ? [new(ChatRole.Assistant, [new FunctionCallContent("follow-up", AiChatProtocol.Tools.RequestHumanFollowUp, new Dictionary<string, object?> { ["conversationSummary"] = "The export fails." })])]
                : [new(ChatRole.Assistant, "Done.")]
        };

        await using var server = await StartServer(new(), configuration => configuration["Email:HumanFollowUpTo"] = address, chatClient);
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);
        await panel.Ask("can I talk to a person?", cancellationToken: TestContext.CancellationToken);

        var told = chatClient.ReceivedConversations[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>().Single().Result?.ToString();
        Assert.Contains(shown ? "The contact form was shown" : "The form wasn't shown", told!);
    }

    private Task Request(AppClient client, string? email, string summary = "The export fails.")
    {
        return client.GetController<IChatbotController>().RequestHumanFollowUp(new() { ConversationSummary = summary, Email = email }, TestContext.CancellationToken);
    }

    private async Task<TestBackgroundJob> WaitForState(AppTestServer server, params string[] states)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(60);

        while (true)
        {
            var job = await server.WaitForBackgroundJob<EmailServiceJobsRunner>(null, TestContext.CancellationToken);

            if (states.Contains(job.State)) return job;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"The request's job is {job.State}, not {string.Join(" or ", states)}.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }

    private async Task<AppTestServer> StartServer(RecordingSender sender, Action<ConfigurationManager>? configure = null, TestChatClient? chatClient = null)
    {
        var server = new AppTestServer();

        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient ?? new())),
            configureTestApiAppServices: services => services.Replace(ServiceDescriptor.Singleton<ISender>(sender)),
            configureTestConfiguration: configuration =>
            {
                configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";
                configuration["Email:HumanFollowUpTo"] = TeamsAddress;
                configure?.Invoke(configuration);
            }).Start(TestContext.CancellationToken);

        return server;
    }

    private sealed class RecordingSender : ISender
    {
        private readonly ConcurrentQueue<EmailData> sent = [];

        public bool Fails { get; init; }

        public async Task<EmailData> WaitForEmailAbout(string person, CancellationToken cancellationToken)
        {
            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(60);

            while (true)
            {
                if (sent.FirstOrDefault(email => email.Body.Contains(person, StringComparison.Ordinal)) is { } email)
                    return email;

                if (DateTimeOffset.UtcNow >= deadline)
                    throw new TimeoutException($"No email about {person} was sent.");

                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }
        }

        public SendResponse Send(IFluentEmail email, CancellationToken? token = null) => throw new NotSupportedException();

        public Task<SendResponse> SendAsync(IFluentEmail email, CancellationToken? token = null)
        {
            if (Fails)
                throw new IOException("The mail server can't be reached.");

            sent.Enqueue(email.Data);
            return Task.FromResult(new SendResponse { MessageId = "test" });
        }
    }
}
