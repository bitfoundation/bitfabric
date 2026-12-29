//+:cnd:noEmit
using Microsoft.Extensions.AI;
using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Server.Api.Features.Chatbot;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
//#endif
using static Boilerplate.Tests.Features.Chatbot.TestAiChatPanel;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>
/// A person asks for a human in the AI chat (See HumanFollowUpCard), the team answers on the Support requests page, and the
/// chat gives the answer back by the request's code.
/// </summary>
[TestClass]
public class SupportRequestsTests
{
    private const string Summary = "The export fails.";
    private const string Answer = "It works again: **export once more**.";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A visitor has to leave a way to reach them. Whoever has the code reads the answer, however they type it, the last one
    /// the team gave; an email tells them it is there, and somebody who left only a phone number is sent nothing.
    /// </summary>
    [TestMethod]
    public async Task AVisitorsRequest_IsAnswered_AndReadBackByItsCode()
    {
        var cancellationToken = TestContext.CancellationToken;
        await using var chat = await Chat.Start(cancellationToken);
        await using var visitor = chat.Server.CreateAppClient();
        await using var team = await chat.SignInTheTeam(cancellationToken);

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => Send(visitor));

        var email = $"{Guid.NewGuid():N}@contoso.test";
        var code = await Send(visitor, email: email);
        var phoneCode = await Send(visitor, phoneNumber: "+31612345678");

        Assert.MatchesRegex("^[A-HJKMNP-Z][A-HJKMNP-Z2-9]{2}-[A-HJKMNP-Z2-9]{3}$", code);
        Assert.AreNotEqual(code, phoneCode);
        Assert.Contains("has not answered", await chat.Read(code, cancellationToken));

        var request = await team.Find(code, cancellationToken);
        Assert.AreEqual(Summary, request.Summary);
        Assert.AreEqual(email, request.Email);
        Assert.IsFalse(request.IsAnswered);

        var answered = await team.Controller.AnswerSupportRequest(new() { Id = request.Id, Answer = "Soon.", Version = request.Version }, cancellationToken);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => team.Controller.AnswerSupportRequest(new() { Id = request.Id, Answer = "Never.", Version = request.Version - 1 }, cancellationToken));
        await team.Controller.AnswerSupportRequest(new() { Id = request.Id, Answer = Answer, Version = answered.Version }, cancellationToken);

        foreach (var typed in new[] { code, code.ToLowerInvariant(), code.Replace("-", ""), $" {code.Replace('-', ' ')} " })
        {
            Assert.Contains(Answer, await chat.Read(typed, cancellationToken), $"'{typed}' doesn't find the request {code}.");
        }

        var told = await chat.Server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.SupportRequestAnswered, cancellationToken);
        Assert.AreEqual(code, told.Token);
        Assert.AreEqual(chat.Server.WebAppAddress, told.Link);

        var phoneRequest = await team.Find(phoneCode, cancellationToken);
        await team.Controller.AnswerSupportRequest(new() { Id = phoneRequest.Id, Answer = Answer, Version = phoneRequest.Version }, cancellationToken);
        Assert.Contains(Answer, await chat.Read(phoneCode, cancellationToken));
        Assert.DoesNotContain(captured => captured.Token == phoneCode, chat.Server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured);

        phoneRequest = await team.Find(phoneCode, cancellationToken);
        await team.Controller.DeleteSupportRequest(phoneRequest.Id, phoneRequest.Version, cancellationToken);
        Assert.Contains("no such request", await chat.Read(phoneCode, cancellationToken));
    }

    /// <summary>A user is reached at their account, whatever the request names, and nobody else reads their answer with the code.</summary>
    [TestMethod]
    public async Task AUsersRequest_IsReadOnlyByThatUserSignedIn()
    {
        var cancellationToken = TestContext.CancellationToken;
        await using var chat = await Chat.Start(cancellationToken);
        await using var team = await chat.SignInTheTeam(cancellationToken);
        await using var user = chat.Server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(user, cancellationToken);

        var code = await Send(user, email: "someone-else@contoso.test");
        var request = await team.Find(code, cancellationToken);
        Assert.AreEqual(email, request.Email);

        await team.Controller.AnswerSupportRequest(new() { Id = request.Id, Answer = Answer, Version = request.Version }, cancellationToken);
        await chat.Server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.SupportRequestAnswered, cancellationToken);

        foreach (Guid? other in new Guid?[] { null, team.UserId })
        {
            var refused = await chat.Read(code, cancellationToken, other);
            Assert.Contains("sign in with the account", refused);
            Assert.DoesNotContain(Answer, refused);
        }

        Assert.Contains(Answer, await chat.Read(code, cancellationToken, userId));
    }

    /// <summary>Codes can't be guessed: past a few wrong ones even a right one has to wait, for that caller alone.</summary>
    [TestMethod]
    public async Task WrongCodes_AreLimited()
    {
        var cancellationToken = TestContext.CancellationToken;
        await using var chat = await Chat.Start(cancellationToken);
        await using var visitor = chat.Server.CreateAppClient();
        var code = await Send(visitor, email: "jane@contoso.test");

        for (var i = 0; i < ChatbotRateLimiter.WrongCodesPerQuarterHour; i++)
        {
            Assert.Contains("has not answered", await chat.Read(code, cancellationToken));
            Assert.Contains("no such request", await chat.Read(i is 0 ? "nonsense" : "AAA-AAA", cancellationToken));
        }

        Assert.Contains("try again later", await chat.Read(code, cancellationToken));
        Assert.Contains("has not answered", await chat.Read(code, cancellationToken, userId: Guid.NewGuid()));
    }

    /// <summary>The model learns the codes the panel kept, so the user can ask about their request without typing one.</summary>
    [TestMethod]
    public async Task TheModelKnowsTheCodesOfTheConversation()
    {
        await using var chat = await Chat.Start(TestContext.CancellationToken);

        await chat.Read("AFC-23B", TestContext.CancellationToken);

        Assert.Contains("{{SupportRequestCodes}}: \"AFC-23B KT7-9WQ\"", chat.Client.ReceivedConversations[^1].First(message => message.Role == ChatRole.System && message.Text.Contains("### Variables", StringComparison.Ordinal)).Text);
    }

    //#if (multitenant == true)
    /// <summary>A tenant's admin answers the requests of their own tenant, and neither sees nor reaches another's.</summary>
    [TestMethod]
    public async Task ATenantsAdmin_SeesOnlyItsOwnRequests()
    {
        var cancellationToken = TestContext.CancellationToken;
        await using var chat = await Chat.Start(cancellationToken);
        await using var team = await chat.SignInTheTeam(cancellationToken);
        await using var visitor = chat.Server.CreateAppClient();
        var request = await team.Find(await Send(visitor, email: "jane@contoso.test"), cancellationToken);

        await using var owner = chat.Server.CreateAppClient();
        var (ownerEmail, _) = await TestAccountUtils.CreateAndSignIn(owner, cancellationToken);
        await TestAccountUtils.Elevate(owner, ownerEmail, cancellationToken);
        var tenant = await owner.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await owner.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        var requests = owner.GetController<IChatbotController>();
        Assert.IsEmpty((await requests.GetSupportRequests(cancellationToken)).Items!);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => requests.AnswerSupportRequest(new() { Id = request.Id, Answer = Answer, Version = request.Version }, cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => requests.DeleteSupportRequest(request.Id, request.Version, cancellationToken));

        var ownCode = await Send(owner);
        Assert.AreEqual(ownCode, (await requests.GetSupportRequests(cancellationToken)).Items!.Single().Code);
    }

    //#endif
    [TestMethod]
    public async Task ARequest_IsRefused_WhileTheChatIsOff()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["FeatureSwitches:AiChat"] = "Off").Start(TestContext.CancellationToken);
        await using var visitor = server.CreateAppClient();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Send(visitor, email: "jane@contoso.test"));
    }

    private async Task<string> Send(AppClient client, string? email = null, string? phoneNumber = null)
    {
        return (await client.GetController<IChatbotController>().RequestHumanFollowUp(new() { ConversationSummary = Summary, Email = email, PhoneNumber = phoneNumber }, TestContext.CancellationToken)).Code!;
    }

    private sealed class Chat(AppTestServer server, TestChatClient client) : IAsyncDisposable
    {
        public AppTestServer Server => server;

        public TestChatClient Client => client;

        public static async Task<Chat> Start(CancellationToken cancellationToken)
        {
            var client = new TestChatClient
            {
                StreamingUpdates = (_, conversation) => conversation[^1].Role == ChatRole.Tool
                    ? [new(ChatRole.Assistant, "Here it is.")]
                    : [new(ChatRole.Assistant, [new FunctionCallContent("read", AiChatProtocol.Tools.GetSupportRequestAnswer, new Dictionary<string, object?> { ["code"] = conversation[^1].Text })])]
            };

            var server = BuildServerWith(client);
            await server.Start(cancellationToken);

            return new(server, client);
        }

        public async Task<Team> SignInTheTeam(CancellationToken cancellationToken)
        {
            var admin = server.CreateAppClient();
            var (_, userId) = await TestAccountUtils.CreateAndSignIn(admin, cancellationToken);

            return new(admin, userId, await TestAccountUtils.MakeGlobalAdmin(admin, userId, cancellationToken));
        }

        /// <summary>What the model is told when somebody gives the chat this code: a visitor, or the user of <paramref name="userId"/>.</summary>
        public async Task<string> Read(string code, CancellationToken cancellationToken, Guid? userId = null)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

            if (userId is not null)
            {
                httpContext.User = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, userId.Value.ToString())], "test"));
            }

            await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, extra: new Dictionary<string, object?> { [AiChatProtocol.SupportRequestCodes] = "AFC-23B KT7-9WQ" });
            await panel.Ask(code, cancellationToken: cancellationToken);

            return client.ReceivedConversations[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>().Last().Result!.ToString()!;
        }

        public ValueTask DisposeAsync() => server.DisposeAsync();
    }

    private sealed class Team(AppClient admin, Guid userId, IAsyncDisposable grant) : IAsyncDisposable
    {
        public Guid UserId => userId;

        public IChatbotController Controller => admin.GetController<IChatbotController>();

        public async Task<SupportRequestDto> Find(string code, CancellationToken cancellationToken)
        {
            return (await Controller.WithQuery($"$filter=Code eq '{code}'").GetSupportRequests(cancellationToken)).Items!.Single();
        }

        public async ValueTask DisposeAsync()
        {
            await grant.DisposeAsync();
            await admin.DisposeAsync();
        }
    }
}
