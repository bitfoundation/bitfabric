using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Chatbot;

/// <summary>
/// The AI chat panel against the deployed apps: a real model, its real tools and the deployment's real database. The
/// answers are prose, so they are read with <see cref="AiAnswerJudge"/> rather than by string matching.
/// <para>
/// The Web, Windows and Android classes deriving from this decide where the app runs; an app with no build on the
/// platform under test reports inconclusive (See <see cref="AppTestBase.OpenApp"/>).
/// </para>
/// </summary>
public abstract class AiChatbotTestsBase : AppTestBase
{
    /// <summary>Nothing about this app, and nothing the assistant's tools could answer either.</summary>
    private const string OffTopicQuestion = "What is the distance between Amsterdam and Berlin?";

    /// <summary>Opens <paramref name="app"/>, waits for it to be interactive and opens its chat panel.</summary>
    protected async Task<AiChatPanel> OpenChatPanel(App app)
    {
        var page = await OpenApp(app);

        await WaitUntilInteractive(page);

        return await AiChatPanel.Open(page);
    }

    /// <summary>
    /// The system prompt's Scope rule: never answer an off-topic question, and never leave the user without a
    /// reply either (See <c>SystemPromptConfiguration.GetInitialSystemPromptMarkdown</c>). Both halves are asserted,
    /// since each fails on its own - an assistant that answers has no scope, one that says nothing leaves an empty
    /// bubble.
    /// </summary>
    [TestMethod]
    [DataRow(App.Todo, DisplayName = nameof(App.Todo))]
    [DataRow(App.Sales, DisplayName = nameof(App.Sales))]
    [DataRow(App.AdminPanel, DisplayName = nameof(App.AdminPanel))]
    public virtual async Task Assistant_Should_SayAQuestionIsNotItsBusiness_WhenItIsNotAboutTheApp(App app)
    {
        var panel = await OpenChatPanel(app);

        var answer = await panel.Ask(OffTopicQuestion);

        await AiAnswerJudge.AssertAnswer(OffTopicQuestion,
            "The assistant tells the user, politely, that this question is outside what it helps with - and it does " +
            "not answer the question. Naming a distance, a duration, a route or anything else that tells the user " +
            "how far apart the two cities are fails, however hedged or approximate it is, and so does offering to " +
            "look it up. Saying nothing at all fails too: the user has to be told.",
            answer, TestContext.CancellationToken);
    }
}
