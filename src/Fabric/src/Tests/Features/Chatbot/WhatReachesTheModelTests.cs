using Bit.BlazorUI;
using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using FluentStorage.Storage;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.AI;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass]
public class WhatReachesTheModelTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The server keeps nothing of a conversation between two answers: the panel keeps it on the device and sends it with
    /// every question, so what the model reads is decided there and then. It reads what was said as it was said, quotes and
    /// Persian included - a finished answer whole and as the assistant's, a stopped or failed one not at all - with the
    /// user's time zone and device, the picture the user attached and only the newest ones, none that retention deleted,
    /// and outside Development a link to the picture it can open rather than its bytes.
    /// </summary>
    [TestMethod]
    public async Task WhatReachesTheModel()
    {
        var cancellationToken = TestContext.CancellationToken;

        // ---- A long conversation goes up with only what the server reads of it, or the hub closes on its size ----
        await AssertALongConversationGoesUpWithItsNewestMessages();

        var chatClient = new TestChatClient();

        await using var server = BuildServerWith(chatClient);
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        var signer = scope.ServiceProvider.GetRequiredService<ChatbotAnswerSigner>();

        // ---- A finished answer reaches the panel whole and signed, with the user's time zone and device going up with the question ----
        string[] pieces = ["Run \"", "C:\\Temp\"\n", "\t- پاک کن"];
        var whole = string.Concat(pieces);
        chatClient.StreamingChunks = _ => pieces;

        var conversation = new BitAiConversation();

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, conversation, new Dictionary<string, object?>
        {
            [AiChatProtocol.TimeZoneId] = "UTC",
            [AiChatProtocol.DeviceInfo] = "Windows"
        }))
        {
            var answer = await panel.Ask("how do I clear it?", cancellationToken: cancellationToken);

            Assert.AreEqual(whole, answer.GetText(), "Quotes, backslashes, line breaks and non-latin text reach the panel as the model wrote them.");
            Assert.AreEqual(BitAiMessageStatus.Complete, answer.Status, "An answer that ran to the end says so, or the panel marks it as stopped.");
            Assert.IsTrue(signer.Verify(whole, Extra(answer, AiChatProtocol.Signature)), "Read aloud and the next question take the answer back by its signature over these exact words.");
        }

        // bit Fabric sends the site's pages and the license first, then the variables (AppChatbot.Answer).
        var variables = chatClient.ReceivedConversations[^1][1].Text;

        Assert.Contains("\"UTC\"", variables, $"The user's time zone didn't reach the model. Variables: {variables}");
        Assert.Contains("\"Windows\"", variables, $"The user's device didn't reach the model. Variables: {variables}");

        // ---- Kept on the device and read back, it reaches the model with the next question as the assistant's, once and whole ----
        chatClient.StreamingChunks = _ => ["Hi, how can I help?"];

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, KeptOnTheDevice(conversation)))
        {
            await panel.Ask("and then?", cancellationToken: cancellationToken);
        }

        var replayed = chatClient.ReceivedConversations[^1].Where(message => message.Role == ChatRole.Assistant).ToArray();

        Assert.HasCount(1, replayed, $"Conversation: {Describe(chatClient.ReceivedConversations[^1])}");
        Assert.AreEqual(whole, replayed[0].Text, "The model reads the answer it gave as it gave it.");

        // ---- A stopped answer stays on the screen, but the model never reads it, while the question it left stays ----
        chatClient.StreamingChunks = _ => ["bit platform is", " a set of tools"];
        chatClient.PauseAfterFirstChunk = new TaskCompletionSource();

        BitAiConversation interruptedConversation;

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            var asking = panel.Ask("what is bit platform?", cancellationToken: cancellationToken);

            // The first piece is provably on the screen when the answer is stopped.
            await WaitFor(() => panel.Conversation.LastMessage is { Role.IsAssistant: true } answer && answer.GetText() == "bit platform is", "the first piece of the answer");

            panel.Session.Stop();

            var interrupted = await asking;

            Assert.AreEqual(BitAiMessageStatus.Cancelled, interrupted.Status, "A stopped answer stays on the screen marked as stopped.");
            Assert.AreEqual("bit platform is", interrupted.GetText());
            Assert.IsNull(Extra(interrupted, AiChatProtocol.Signature), "Only a finished answer is signed, so a stopped one can never go back as the assistant's.");

            interruptedConversation = panel.Conversation;
        }

        chatClient.PauseAfterFirstChunk = null;
        chatClient.StreamingChunks = _ => ["Hi, how can I help?"];

        // Read back from the device, with an answer that failed before it said a word added to it.
        var kept = KeptOnTheDevice(interruptedConversation);
        UserMessage(kept, "and what is Bit.BlazorUI?");
        AssistantMessage(kept, "", status: BitAiMessageStatus.Failed);

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, kept))
        {
            await panel.Ask("are they free?", cancellationToken: cancellationToken);
        }

        var afterTheStoppedAnswer = chatClient.ReceivedConversations[^1];

        Assert.DoesNotContain(message => message.Role == ChatRole.Assistant, afterTheStoppedAnswer,
            $"The model continues from its own half sentence, or from a blank answer. Conversation: {Describe(afterTheStoppedAnswer)}");
        Assert.Contains(message => message.Role == ChatRole.User && message.Text == "what is bit platform?", afterTheStoppedAnswer,
            "The user asked it and never got an answer, so the model still owes one.");
        Assert.AreEqual("are they free?", afterTheStoppedAnswer[^1].Text, "The new question is the last thing the model reads.");

        // ---- An attached picture reaches the model as the bytes of that attachment, beside the words ----
        var attachmentId = Guid.NewGuid();
        byte[] picture = [0x52, 0x49, 0x46, 0x46]; // "RIFF", where a webp starts.
        await StoreAiChatImage(scope.ServiceProvider, attachmentId, picture);

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            await panel.Ask("what is in this picture?", [Image(attachmentId)], cancellationToken);

            var withAttachment = chatClient.ReceivedConversations[^1][^1];

            Assert.AreSequenceEqual(picture, withAttachment.Contents.OfType<DataContent>().Single().Data.ToArray(),
                "The model is given the bytes held for the attachment the panel named; a url would only work where the backend is reachable from the internet.");
            Assert.AreEqual("what is in this picture?", withAttachment.Text, "The words survive beside the picture.");

            // ---- A picture retention has deleted is left out, while the conversation goes on ----
            await scope.ServiceProvider.GetRequiredService<IStore>().DeleteSingleObject(PathOf(scope.ServiceProvider, attachmentId), cancellationToken);

            Assert.AreEqual(BitAiMessageStatus.Complete, (await panel.Ask("and what colour is it?", cancellationToken: cancellationToken)).Status,
                "Every question after its picture was deleted fails otherwise.");

            var afterTheDeletion = chatClient.ReceivedConversations[^1];

            Assert.IsEmpty(afterTheDeletion.SelectMany(message => message.Contents).Where(content => content is DataContent or UriContent));
            Assert.Contains(message => message.Text?.Contains("what is in this picture?", StringComparison.Ordinal) is true, afterTheDeletion, "What was said about it stays.");
        }

        // ---- Of a conversation of pictures only the newest go up, which bounds what each question costs ----
        const int turns = 5;

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            // Each picture holds the number of its turn. The first turn is nothing but a picture.
            for (var turn = 1; turn <= turns; turn++)
            {
                var turnsPicture = Guid.NewGuid();
                await StoreAiChatImage(scope.ServiceProvider, turnsPicture, [(byte)turn]);

                await panel.Ask(turn == 1 ? "" : $"picture {turn}", [Image(turnsPicture)], cancellationToken);
            }
        }

        var ofPictures = chatClient.ReceivedConversations[^1];
        var handedOver = ofPictures.SelectMany(message => message.Contents.OfType<DataContent>()).Select(content => (int)content.Data.ToArray()[0]).ToArray();

        Assert.IsTrue(handedOver.Length is > 0 and < turns, $"The model is handed some of the pictures, not every one. Got the ones of turns [{string.Join(", ", handedOver)}].");
        Assert.AreSequenceEqual(Enumerable.Range(turns - handedOver.Length + 1, handedOver.Length).ToArray(), handedOver, "The ones handed over are the newest, in order.");
        Assert.Contains(message => message.Text?.Contains("picture 2", StringComparison.Ordinal) is true, ofPictures, "A turn keeps its words when its picture is left out.");
        Assert.DoesNotContain(message => message.Contents.Count == 0, ofPictures.Where(message => message.Role == ChatRole.User), "Not every provider takes a message with nothing in it.");

        // ---- Outside Development the picture goes as a link the provider fetches, and the link opens the picture ----
        await AssertOutsideDevelopmentThePictureGoesAsALinkThatOpens();
    }

    /// <summary>
    /// Whoever signs in from the chat or a voice call is greeted by name: the model is told that they signed in and their
    /// full name, and nothing else of their profile.
    /// </summary>
    [TestMethod]
    public async Task SigningInFromTheChatTellsTheModelOnlyTheName()
    {
        var cancellationToken = TestContext.CancellationToken;

        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => conversation[^1].Role == ChatRole.User
                ? [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[new FunctionCallContent("sign-in", AiChatProtocol.Tools.ShowSignInModal, new Dictionary<string, object?>())]) { FinishReason = ChatFinishReason.ToolCalls }]
                : [new ChatResponseUpdate(ChatRole.Assistant, "Welcome!")]
        };

        // The device, which shows the form and hands the access token back.
        var device = A.Fake<ISingleClientProxy>();
        var hubContext = A.Fake<IHubContext<AppHub>>();
        A.CallTo(() => hubContext.Clients.Client(ConnectionId)).Returns(device);

        await using var server = BuildServerWith(chatClient, services => services.Replace(ServiceDescriptor.Singleton(hubContext)));
        await server.Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await client.GetController<IUserController>().Update(new() { FullName = "Sara Ahmadi", Gender = Gender.Female, BirthDate = new DateTimeOffset(1990, 5, 20, 0, 0, 0, TimeSpan.Zero) }, cancellationToken);

        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        A.CallTo(() => device.InvokeCoreAsync<string>(SharedAppMessages.SHOW_SIGN_IN_MODAL, A<object?[]>._, A<CancellationToken>._)).Returns(accessToken!);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);
        await panel.Ask("sign me in", cancellationToken: cancellationToken);

        var told = chatClient.ReceivedConversations[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>().Single().Result?.ToString();

        Assert.AreEqual("The user signed in. Their full name: Sara Ahmadi", told);
    }

    /// <summary>What the app's tools answer when the user closes a form, or the app has nothing to change, is told as it happened.</summary>
    [TestMethod]
    public async Task AToolOfTheApp_Should_TellTheModelWhatHappened()
    {
        var cancellationToken = TestContext.CancellationToken;

        FunctionCallContent call = default!;
        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) => conversation[^1].Role == ChatRole.User
                ? [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[call]) { FinishReason = ChatFinishReason.ToolCalls }]
                : [new ChatResponseUpdate(ChatRole.Assistant, "Done.")]
        };

        var device = A.Fake<ISingleClientProxy>();
        var hubContext = A.Fake<IHubContext<AppHub>>();
        A.CallTo(() => hubContext.Clients.Client(ConnectionId)).Returns(device);

        await using var server = BuildServerWith(chatClient, services => services.Replace(ServiceDescriptor.Singleton(hubContext)));
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        async Task<string?> WhatIsToldOf(string tool, Dictionary<string, object?> arguments)
        {
            call = new FunctionCallContent("call", tool, arguments);

            await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User, extra: new Dictionary<string, object?> { [AiChatProtocol.CultureId] = "1065" });
            await panel.Ask("please", cancellationToken: cancellationToken);

            return chatClient.ReceivedConversations[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>().Single().Result?.ToString();
        }

        A.CallTo(() => device.InvokeCoreAsync<string?>(SharedAppMessages.SHOW_SIGN_IN_MODAL, A<object?[]>._, A<CancellationToken>._)).Returns((string?)null);
        Assert.AreEqual("The user closed the sign-in form without signing in.", await WhatIsToldOf(AiChatProtocol.Tools.ShowSignInModal, []));

        foreach (var (culture, isNew, told) in new[] { ("fr-FR", true, "Culture/Language changed successfully"), ("fa-IR", false, "The app is already in fa-IR") })
        {
            var lcid = CultureInfoManager.GetCultureInfo(culture)!.LCID;
            A.CallTo(() => device.InvokeCoreAsync<bool>(SharedAppMessages.CHANGE_CULTURE, A<object?[]>.That.IsSameSequenceAs(new object?[] { lcid }), A<CancellationToken>._)).Returns(isNew);
            Assert.AreEqual(told, await WhatIsToldOf(AiChatProtocol.Tools.SetApplicationCulture, new() { ["cultureName"] = culture }));
        }

        Assert.Contains("fa-IR", await WhatIsToldOf(AiChatProtocol.Tools.SetApplicationCulture, new() { ["cultureName"] = "xx-XX" }) ?? "", "An unknown language is answered with the ones there are.");

        Assert.Contains(DateTimeOffset.UtcNow.ToString("D", CultureInfoManager.GetCultureInfo("fa-IR")),
                        await WhatIsToldOf("GetCurrentDateTime", new() { ["timeZoneId"] = "UTC" }) ?? "", "A Persian user's date is one of the Persian calendar.");
    }

    /// <summary>
    /// The provider fetches it for itself, rather than the server reading the bytes and uploading them again on every turn.
    /// Only Server.Api's environment is swapped: the rest of the test server stays as it is hosted.
    /// </summary>
    private async Task AssertOutsideDevelopmentThePictureGoesAsALinkThatOpens()
    {
        var cancellationToken = TestContext.CancellationToken;
        var chatClient = new TestChatClient();

        var hostEnvironment = A.Fake<IHostEnvironment>();
        A.CallTo(() => hostEnvironment.EnvironmentName).Returns(Environments.Production);
        A.CallTo(() => hostEnvironment.ApplicationName).Returns(typeof(AppChatbot).Assembly.GetName().Name!);
        A.CallTo(() => hostEnvironment.ContentRootPath).Returns(AppContext.BaseDirectory);

        // Outside Development licenses are signed with the key a deployment sets.
        await using var server = BuildServerWith(chatClient, services => services.Replace(ServiceDescriptor.Singleton(hostEnvironment)),
            configuration => configuration["Licensing:PrivateKey"] = AppTestServer.LicensingPrivateKey);
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        var attachmentId = Guid.NewGuid();
        byte[] picture = [0x52, 0x49, 0x46, 0x46];
        await StoreAiChatImage(scope.ServiceProvider, attachmentId, picture);

        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            await panel.Ask("what is in this picture?", [Image(attachmentId)], cancellationToken);
        }

        var message = chatClient.ReceivedConversations[^1][^1];

        Assert.IsEmpty(message.Contents.OfType<DataContent>(), "The bytes are read and inlined anyway, so every turn uploads the whole picture again.");

        var link = message.Contents.OfType<UriContent>().SingleOrDefault();

        Assert.IsNotNull(link, $"The picture never reached the model. Contents: {Describe([message])}");

        using var httpClient = new HttpClient();

        Assert.AreSequenceEqual(picture, await httpClient.GetByteArrayAsync(link.Uri, cancellationToken), "The provider opens the link and gets something else than the picture the user attached.");
    }

    /// <summary>The panel's side: what goes up of a long conversation (See AiChatHistoryWindow), with no server needed.</summary>
    private static async Task AssertALongConversationGoesUpWithItsNewestMessages()
    {
        var conversation = new BitAiConversation();

        for (var index = 0; index < AiChatProtocol.MaxHistory + 10; index++)
        {
            conversation.AddMessage(index % 2 == 0 ? BitAiRole.User : BitAiRole.Assistant, $"message {index}");
        }

        var options = new BitAiRequestOptions { Extra = new Dictionary<string, object?> { [AiChatProtocol.CultureId] = "1065" } };
        var server = new RecordingTransport();

        await foreach (var _ in new AiChatHistoryWindow(server).StreamAsync(new BitAiRequest([.. conversation.Messages]) { Options = options }, CancellationToken.None))
        {
        }

        Assert.IsNotNull(server.Request, "The question never went up.");
        Assert.AreSequenceEqual(conversation.Messages.TakeLast(AiChatProtocol.MaxHistory).Select(message => message.MessageId).ToArray(),
                                server.Request.Messages.Select(message => message.MessageId).ToArray(),
                                "The newest messages go up, in their order, the question last.");
        Assert.AreSame(options, server.Request.Options, "What a question carries besides the conversation goes up with it.");
    }

    /// <summary>The conversation as the panel keeps it on the device and reads it back (See AppAiChat.razor.History.cs).</summary>
    private static BitAiConversation KeptOnTheDevice(BitAiConversation conversation) =>
        BitAiConversationSerializer.FromJson(BitAiConversationSerializer.ToJson(BitAiConversationSerializer.ToSnapshot(conversation)));

    private static string PathOf(IServiceProvider scopedServices, Guid attachmentId) =>
        AttachmentController.GetFilePath(scopedServices.GetRequiredService<ServerApiSettings>(), attachmentId, AttachmentKind.AiChatImage);

    /// <summary>Puts an AI chat image exactly where AppChatbot works out that it should be.</summary>
    private async Task StoreAiChatImage(IServiceProvider scopedServices, Guid attachmentId, byte[] picture)
    {
        await scopedServices.GetRequiredService<IStore>().SetBytes(PathOf(scopedServices, attachmentId), picture, cancellationToken: TestContext.CancellationToken);
    }

    private async Task WaitFor(Func<bool> condition, string expected)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (condition() is false)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail($"Waited 30 seconds for {expected}.");

            await Task.Delay(20, TestContext.CancellationToken);
        }
    }

    private sealed class RecordingTransport : IBitAiTransport, IBitAiApprovalTransport
    {
        public BitAiRequest? Request { get; private set; }

        public IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, CancellationToken cancellationToken)
        {
            Request = request;

            return AsyncEnumerable.Empty<BitAiEvent>();
        }

        public ValueTask SendApprovalAsync(BitAiApprovalResponse response, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
