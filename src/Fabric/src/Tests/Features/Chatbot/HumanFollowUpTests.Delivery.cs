using System.Collections.Concurrent;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Chatbot;
using FluentEmail.Core;
using FluentEmail.Core.Interfaces;
using FluentEmail.Core.Models;
using Hangfire;
using Hangfire.States;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>A person's request for a human as the email that carries it is sent: nothing else keeps it.</summary>
[TestClass]
public class HumanFollowUpDeliveryTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ARequest_WhoseEmailKeepsFailing_Should_StayWithTheJobs()
    {
        var sender = new RecordingSender { Fails = true };
        await using var server = await StartServer(sender);
        await Request(server, "jane@contoso.test");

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

    [TestMethod]
    public async Task ARequestsEmail_Should_BeAnsweredToThePerson()
    {
        var sender = new RecordingSender();
        await using var server = await StartServer(sender);
        await Request(server, "jane@contoso.test");

        await WaitForState(server, SucceededState.StateName);

        var email = sender.Sent.Single();
        Assert.AreEqual("info@bitplatform.dev", email.ToAddresses.Single().EmailAddress);
        Assert.HasCount(1, email.ReplyToAddresses, "Whoever presses Reply writes to the address no one reads.");
        Assert.AreEqual("jane@contoso.test", email.ReplyToAddresses[0].EmailAddress);
    }

    [TestMethod]
    public async Task ARequest_WhoseAddressHasATypingMistake_Should_StillReachTheTeam()
    {
        var sender = new RecordingSender();
        await using var server = await StartServer(sender);
        await Request(server, "jane doe@contoso.test");

        await WaitForState(server, SucceededState.StateName);

        var email = sender.Sent.Single();
        Assert.IsEmpty(email.ReplyToAddresses);
        Assert.Contains("jane doe@contoso.test", email.Body);
    }

    private async Task Request(AppTestServer server, string email)
    {
        await using var client = server.CreateAppClient();

        await client.GetController<IChatbotController>().RequestHumanFollowUp(new()
        {
            ConversationSummary = "The export fails.",
            Email = email
        }, TestContext.CancellationToken);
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

    private async Task<AppTestServer> StartServer(RecordingSender sender)
    {
        var server = new AppTestServer();

        await server.Build(configureTestApiAppServices: services => services.Replace(ServiceDescriptor.Singleton<ISender>(sender)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(TestContext.CancellationToken);

        return server;
    }

    private sealed class RecordingSender : ISender
    {
        public bool Fails { get; init; }

        public ConcurrentQueue<EmailData> Sent { get; } = [];

        public SendResponse Send(IFluentEmail email, CancellationToken? token = null) => throw new NotSupportedException();

        public Task<SendResponse> SendAsync(IFluentEmail email, CancellationToken? token = null)
        {
            if (Fails)
                throw new IOException("The mail server can't be reached.");

            Sent.Enqueue(email.Data);
            return Task.FromResult(new SendResponse { MessageId = "test" });
        }
    }
}
