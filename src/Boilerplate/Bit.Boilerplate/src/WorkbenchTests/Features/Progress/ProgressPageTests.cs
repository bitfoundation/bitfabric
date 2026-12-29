using Bunit;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Boilerplate.Workbench.Components.Pages;
using Boilerplate.Workbench.Components.Progress;

namespace Boilerplate.WorkbenchTests.Features.Progress;

/// <summary>A task's page, rendered in memory against the review of a running Workbench.</summary>
[TestClass, TestCategory("IntegrationTest")]
public class ProgressPageTests
{
    private const string SecretField = ".ask-secret textarea";

    /// <summary>Stores a secret once the test lets it, or fails the way the tool would.</summary>
    private sealed class SecretsOfATest(string? problem) : WorkbenchSecrets(NullLogger<WorkbenchSecrets>.Instance)
    {
        public TaskCompletionSource Started { get; } = new();

        public TaskCompletionSource Finish { get; } = new();

        protected override async Task<string?> RunTool(string tool, IReadOnlyList<string> arguments, string input, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Finish.Task.WaitAsync(cancellationToken);

            return problem;
        }
    }

    private static async Task<(WorkbenchTestServer Server, WorkbenchProgressAgent Agent, string Id)> AskForASecret()
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, null, null, null,
            [new("smtp", "The mail server's key?", null, "secret", null, null, Secret: new("github", "SMTP", null))], null), CancellationToken.None);

        return (server, agent, id!);
    }

    private static BunitContext Create(WorkbenchTestServer server, WorkbenchSecrets secrets) => WorkbenchBunit.Create(server: server, configureServices: services =>
    {
        services.RemoveAll<WorkbenchSecrets>();
        services.AddSingleton(secrets);
    });

    private static void Store(IRenderedComponent<ProgressPage> cut, string secret)
    {
        cut.WaitForElement(SecretField, TimeSpan.FromSeconds(20)).Input(secret);
        cut.FindAll(".ask-secret button").Single(b => b.TextContent.Trim() == WorkbenchStrings.ProgressSecretStore).Click();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AMessageOfSomeoneWithoutAName_Should_BeYoursOnThisComputerOnly(bool isGuest)
    {
        var server = await WorkbenchTestsInitializer.SharedServer;
        var agent = server.Services.GetRequiredService<WorkbenchProgressAgent>();
        var (id, _) = await agent.Create("Claude Code", new(null, "Deploy", null, null, [new("vm", "Get a server", "you", "doing", null, null)], null, null, null, null), CancellationToken.None);

        await using var ctx = WorkbenchBunit.Create(isLocal: isGuest is false, server: server, isInvited: isGuest);
        var cut = ctx.Render<ProgressPage>(p => p.Add(x => x.TaskId, id));

        cut.WaitForState(() => DidIt() is { } button && button.HasAttribute("disabled") is false, TimeSpan.FromSeconds(20));
        DidIt()!.Click();

        var task = await WorkbenchTestReviewer.WaitFor(() => agent.GetTask(id!, CancellationToken.None), t => t!.Feed.Length > 0);

        Assert.AreEqual(isGuest ? WorkbenchStrings.Reviewer : WorkbenchStrings.ProgressYou, task!.Feed.Single().Author);

        AngleSharp.Dom.IElement? DidIt() => cut.FindAll("button").SingleOrDefault(b => b.TextContent.Trim() == WorkbenchStrings.ProgressDidIt);
    }

    [TestMethod]
    public async Task ASecretThatCouldNotBeStored_Should_StayInItsFieldUntilItIs()
    {
        var (server, agent, id) = await AskForASecret();
        var secrets = new SecretsOfATest("gh isn't signed in.");

        await using var ctx = Create(server, secrets);
        var cut = ctx.Render<ProgressPage>(p => p.Add(x => x.TaskId, id));

        secrets.Finish.SetResult();
        Store(cut, "hunter2");

        cut.WaitForAssertion(() => Assert.IsFalse(cut.FindAll(".ask-secret button").Single(b => b.TextContent.Trim() == WorkbenchStrings.ProgressSecretStore).HasAttribute("disabled")), TimeSpan.FromSeconds(10));

        Assert.AreEqual("hunter2", cut.Find(SecretField).GetAttribute("value"), "Nobody has to look for the key again.");
        Assert.IsEmpty(ctx.Services.GetRequiredService<WorkbenchDraftStore>().Drafts, "A secret is saved nowhere else.");
        Assert.IsTrue((await agent.GetTask(id, CancellationToken.None))!.Asks.Single().IsOpen);
    }

    [TestMethod]
    public async Task ASecretBeingStoredWhenThePageCloses_Should_StillAnswerItsQuestion()
    {
        var (server, agent, id) = await AskForASecret();
        var secrets = new SecretsOfATest(problem: null);

        await using var ctx = Create(server, secrets);

        Store(ctx.Render<ProgressPage>(p => p.Add(x => x.TaskId, id)), "hunter2");
        await secrets.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);

        await ctx.DisposeComponentsAsync();
        secrets.Finish.SetResult();

        await WorkbenchTestReviewer.WaitFor(() => agent.GetTask(id, CancellationToken.None), task => task!.Asks.Single().IsOpen is false);
    }

    [TestMethod]
    public async Task ALongPlan_Should_FoldAlsoWhenItIsOneLine()
    {
        await using var ctx = WorkbenchBunit.Create();

        Assert.IsEmpty(ctx.Render<ProgressPlan>(p => p.Add(x => x.Markdown, "# Plan\n\nShort.")).FindAll(".plan-toggle"));

        var cut = ctx.Render<ProgressPlan>(p => p.Add(x => x.Markdown, string.Join(' ', Enumerable.Repeat("word", 1000))));

        Assert.HasCount(1, cut.FindAll(".is-collapsed"));

        cut.Find(".plan-toggle").Click();

        Assert.IsEmpty(cut.FindAll(".is-collapsed"));
    }
}
