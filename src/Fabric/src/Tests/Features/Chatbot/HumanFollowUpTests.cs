using System.Collections.Concurrent;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Chatbot;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>
/// A person's request for a human, made in the AI chat when it couldn't help (See HumanFollowUpCard): it reaches the team
/// by email, with what the person or the model wrote encoded, and a signed-in user's own details rather than any the
/// request names.
/// </summary>
[TestClass]
public class HumanFollowUpTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnAnonymousRequest_Should_ReachTheTeam_WithItsTextEncoded()
    {
        var emails = new HeldEmails();
        await using var server = await StartServer(emails);
        await using var client = server.CreateAppClient();

        var code = (await client.GetController<IChatbotController>().RequestHumanFollowUp(new()
        {
            ConversationSummary = "The export <script>alert(1)</script> fails.",
            Email = "jane@contoso.test"
        }, TestContext.CancellationToken)).Code!;

        var email = emails.Single();
        Assert.Contains(code, email.Body);
        Assert.Contains(PageUrls.SupportRequests, email.Body, "The team isn't told where to answer.");
        Assert.Contains("jane@contoso.test", email.Body);
        Assert.Contains("The export &lt;script&gt;alert(1)&lt;/script&gt; fails.", email.Body);
        Assert.DoesNotContain("<script>", email.Body, "Nothing the person or the model wrote renders.");
        Assert.Contains("nobody has checked", email.Body, "The team takes what was typed for an account's own details.");
    }

    [TestMethod]
    public async Task AnAnonymousRequest_Should_NameAWayToReachThePerson()
    {
        var emails = new HeldEmails();
        await using var server = await StartServer(emails);
        await using var client = server.CreateAppClient();

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IChatbotController>().RequestHumanFollowUp(new()
        {
            ConversationSummary = "The export fails."
        }, TestContext.CancellationToken));

        Assert.IsEmpty(emails);
    }

    [TestMethod]
    public async Task ARequest_Should_BeRefused_WhileTheChatIsOff()
    {
        var emails = new HeldEmails();
        await using var server = await StartServer(emails, configuration => configuration["FeatureSwitches:AiChat"] = "Off");
        await using var client = server.CreateAppClient();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => client.GetController<IChatbotController>().RequestHumanFollowUp(new()
        {
            ConversationSummary = "The export fails.",
            Email = "jane@contoso.test"
        }, TestContext.CancellationToken));

        Assert.IsEmpty(emails);
    }

    [TestMethod]
    public async Task ASignedInUsersRequest_Should_CarryTheirOwnEmail_NotTheOneItNames()
    {
        var emails = new HeldEmails();
        await using var server = await StartServer(emails);
        var account = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = account, Password = TestUsers.Password }, TestContext.CancellationToken);

        await client.GetController<IChatbotController>().RequestHumanFollowUp(new()
        {
            ConversationSummary = "The export fails.",
            Email = "someone-else@contoso.test"
        }, TestContext.CancellationToken);

        var email = emails.Single();
        Assert.Contains(account, email.Body);
        Assert.DoesNotContain("someone-else@contoso.test", email.Body);
        Assert.Contains("are their account's", email.Body);
    }

    /// <summary>Such an account comes from an outside sign-in that gives neither, and its request's code reads the answer in the chat.</summary>
    [TestMethod]
    public async Task ASignedInUsersRequest_Should_BeKept_WithoutAnEmailOrPhoneOfTheirs()
    {
        var emails = new HeldEmails();
        await using var server = await StartServer(emails);
        var account = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = account, Password = TestUsers.Password }, TestContext.CancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Email == account)
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.Email, (string?)null).SetProperty(u => u.NormalizedEmail, (string?)null), TestContext.CancellationToken);
        }

        var code = (await client.GetController<IChatbotController>().RequestHumanFollowUp(new() { ConversationSummary = "The export fails." }, TestContext.CancellationToken)).Code;

        Assert.Contains(code!, emails.Single().Body);
    }

    private async Task<AppTestServer> StartServer(HeldEmails emails, Action<ConfigurationManager>? configure = null)
    {
        var server = new AppTestServer();

        await server.Build(configureTestApiAppServices: services =>
        {
            // The emails are read here rather than sent; every other job goes on to Hangfire.
            var jobClient = services.Last(descriptor => descriptor.ServiceType == typeof(Hangfire.IBackgroundJobClient));
            services.Replace(ServiceDescriptor.Singleton<Hangfire.IBackgroundJobClient>(serviceProvider => new EmailsHeldBack((Hangfire.IBackgroundJobClient)(jobClient.ImplementationInstance
                ?? jobClient.ImplementationFactory?.Invoke(serviceProvider)
                ?? ActivatorUtilities.CreateInstance(serviceProvider, jobClient.ImplementationType!)), emails)));
        }, configureTestConfiguration: configure).Start(TestContext.CancellationToken);

        return server;
    }

    public sealed record HeldEmail(string Body);

    public sealed class HeldEmails : ConcurrentQueue<HeldEmail>;

    private sealed class EmailsHeldBack(Hangfire.IBackgroundJobClient inner, HeldEmails emails) : Hangfire.IBackgroundJobClient
    {
        public string Create(Hangfire.Common.Job job, Hangfire.States.IState state)
        {
            if (job.Method.Name is nameof(EmailServiceJobsRunner.SendHumanFollowUpJob))
            {
                emails.Enqueue(new((string)job.Args[1]!));
                return $"held-{Guid.NewGuid():N}";
            }

            return inner.Create(job, state);
        }

        public bool ChangeState(string jobId, Hangfire.States.IState state, string expectedState)
            => jobId.StartsWith("held-", StringComparison.Ordinal) || inner.ChangeState(jobId, state, expectedState);
    }
}
