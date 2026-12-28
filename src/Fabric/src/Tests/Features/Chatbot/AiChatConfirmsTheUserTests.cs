using System.Text.Json;
using Bit.Fabric.Server.Api.Features.Monitoring;
using Microsoft.Extensions.AI;

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public class AiChatConfirmsTheUserTests : AiChatPanelTestBase
{
    private const string Question = "who changed what this week?";
    private const string ReadCall = "activity";

    /// <summary>
    /// The assistant reads the activity log once the user confirmed it's them, in the window the Activity log page asks with
    /// (bitfabric-internal/specs/audit-log.md): turned down, nothing is read; confirmed, it reads the rows whole, and asks
    /// nothing the next time.
    /// </summary>
    [TestMethod]
    public async Task AiChatConfirmsTheUser()
    {
        var cancellationToken = TestContext.CancellationToken;

        var chatClient = new TestChatClient
        {
            StreamingUpdates = (_, conversation) =>
            {
                var asked = conversation.Count(message => message.Role == ChatRole.User);

                return conversation[^1].Role == ChatRole.User
                    ? [new ChatResponseUpdate(ChatRole.Assistant, (IList<AIContent>)[new FunctionCallContent($"{ReadCall}-{asked}", nameof(ProjectMonitoringMcpTools.GetActivity), new Dictionary<string, object?>())]) { FinishReason = ChatFinishReason.ToolCalls }]
                    : [new ChatResponseUpdate(ChatRole.Assistant, $"Answer {asked}.")];
            }
        };

        await using var server = new AppTestServer(Context);
        await server.Build(
            // The model, and only the model (See TestChatClient).
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        // With her password, which confirms nothing: a mailed code would.
        await user.SignIn(Page, server);

        // A team of her own, whose admin sees its activity log.
        var team = Guid.NewGuid().ToString();
        await Page.GoToInApp(PageUrls.ManageMyTenants);
        await Page.WaitForBlazorInteractive();
        await Page.GetByPlaceholder(AppStrings.EnterTenantName).First.FillEnsuringStable(team);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).First.ClickAsync();
        await Expect(Page.GetByText(team).First).ToBeVisibleAsync();

        var panel = await OpenChatPanel();
        var confirmation = Page.Locator(".elevated-access");

        // ---- Turned down: nothing is read, and the assistant is told so ----
        await SendChatMessage(panel, Question, chatClient);
        await Expect(confirmation).ToBeVisibleAsync();
        await confirmation.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }).ClickAsync();

        await Expect(panel.GetByText("Answer 1.")).ToBeVisibleAsync();
        await Expect(confirmation).ToHaveCountAsync(0);

        var turnedDown = ReadResult(chatClient, 1);
        Assert.IsTrue(turnedDown.TryGetProperty("message", out _), $"The assistant isn't told why it got nothing: {turnedDown}");
        Assert.IsFalse(turnedDown.TryGetProperty("rows", out _), "The activity log was read without a confirmation.");

        // ---- Confirmed: the answer goes on by itself, with the rows as the page shows them ----
        await SendFollowUpMessage(panel, Question, chatClient);
        await Expect(confirmation).ToBeVisibleAsync();

        var code = await server.WaitForCapturedEmail(user.Email, captured => captured.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(confirmation, code.Token!);

        await Expect(panel.GetByText("Answer 2.")).ToBeVisibleAsync();
        await Expect(confirmation).ToHaveCountAsync(0);
        AssertReadTheSignIns(ReadResult(chatClient, 2));

        // ---- Asked again within the confirmation's time: no window ----
        await SendFollowUpMessage(panel, Question, chatClient);

        await Expect(panel.GetByText("Answer 3.")).ToBeVisibleAsync();
        AssertReadTheSignIns(ReadResult(chatClient, 3));
    }

    private static void AssertReadTheSignIns(JsonElement result)
    {
        Assert.IsTrue(result.TryGetProperty("rows", out var rows), $"The activity log wasn't read: {result}");
        Assert.Contains(row => row.TryGetProperty("ip", out var ip) && string.IsNullOrEmpty(ip.GetString()) is false, rows.EnumerateArray().ToArray(), "No row says where it was done from.");
    }

    /// <summary>What the model was told the tool's <paramref name="time"/>th call did.</summary>
    private static JsonElement ReadResult(TestChatClient chatClient, int time)
    {
        var result = chatClient.ReceivedConversations
            .SelectMany(conversation => conversation)
            .SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>()
            .First(content => content.CallId == $"{ReadCall}-{time}").Result;

        return result is JsonElement json ? json : JsonSerializer.SerializeToElement(result);
    }
}
