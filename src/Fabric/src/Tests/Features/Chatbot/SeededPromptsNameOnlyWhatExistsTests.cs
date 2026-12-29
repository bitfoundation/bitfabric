using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using Bit.Fabric.Shared.Features.Chatbot;
using Microsoft.Extensions.AI;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass]
public class SeededPromptsNameOnlyWhatExistsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The seeded system prompts are all the model is told of what it may do, and nothing checks them as they are written:
    /// a tool they name that the chatbot doesn't have is a call that does nothing, and a <c>{{Variable}}</c> the chatbot
    /// doesn't supply reaches the model as a literal placeholder. Both happened; this holds for every edit to come.
    /// </summary>
    [TestMethod]
    public async Task SeededPromptsNameOnlyWhatExists()
    {
        var cancellationToken = TestContext.CancellationToken;
        var chatClient = new TestChatClient();

        await using var server = BuildServerWith(chatClient);
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        // The tools the agent is given. [McpServerTool] is a smaller set, what is also safe at /mcp.
        var tools = scope.ServiceProvider.GetRequiredService<AppChatbot>().GetAIFunctions().Select(function => function.Name).ToArray();

        Assert.IsNotEmpty(tools, "The chatbot registers no tool at all, so a green result would mean nothing.");

        // The variables the chatbot supplies are the ones it writes into the Variables message on every question.
        await using (var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User))
        {
            await panel.Ask("what time is it?", cancellationToken: cancellationToken);
        }

        // bit Fabric sends the site's pages and the license first, then the variables (AppChatbot.Answer).
        var suppliedVariables = Regex.Matches(chatClient.ReceivedConversations[^1][1].Text, @"\{\{(?<name>[A-Za-z]+)\}\}").Select(match => match.Groups["name"].Value).ToArray();

        Assert.IsNotEmpty(suppliedVariables, "The chatbot wrote no variable for the model.");

        foreach (var prompt in (string[])[
            SystemPromptConfiguration.GetInitialSystemPromptMarkdown(),
        ])
        {
            // A backtick-quoted PascalCase word is a tool's name: the urls, paths and values a prompt quotes are lower case.
            foreach (var tool in Regex.Matches(prompt, "`(?<tool>[A-Z][A-Za-z]+)`").Select(match => match.Groups["tool"].Value).Distinct())
            {
                Assert.Contains(tool, tools, $"The seeded prompt tells the model to call '{tool}', which the chatbot doesn't have. It has: [{string.Join(", ", tools)}].");
            }

            foreach (var variable in Regex.Matches(prompt, @"\{\{(?<name>[A-Za-z]+)\}\}").Select(match => match.Groups["name"].Value).Distinct())
            {
                Assert.Contains(variable, suppliedVariables, $"The seeded prompt names '{{{{{variable}}}}}', which reaches the model as it is. Supplied: [{string.Join(", ", suppliedVariables)}].");
            }
        }
    }

    /// <summary>Its links are bit Fabric's own, those of its website and of its app, and none of the apps the template is shown with.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheSeededPrompt_Should_LeadToBitFabricsOwnSiteAndApps()
    {
        var prompt = SystemPromptConfiguration.GetInitialSystemPromptMarkdown();

        Assert.IsEmpty(Regex.Matches(prompt, @"https?://[^\s)]*admin-?panel[^\s)]*", RegexOptions.IgnoreCase).Select(match => match.Value));

        Assert.DoesNotContain("[website]({{WebAppUrl}})", prompt, "The app's address isn't the website's.");
    }
}
