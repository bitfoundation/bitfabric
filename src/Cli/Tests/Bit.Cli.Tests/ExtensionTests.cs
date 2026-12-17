using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Bit.Cli.Extension;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class ExtensionTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("off", "all", TelemetryLevel.Errors)]
    [DataRow("errors", "all", TelemetryLevel.Errors)]
    [DataRow("all", null, TelemetryLevel.All)]
    [DataRow("errors", "off", TelemetryLevel.Errors)]
    public void VsCodesTelemetrySetting_Should_CapWhatTheProjectAllows(string cap, string? projectLevel, TelemetryLevel expected)
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { [TelemetryDecision.MaxVariable] = cap });
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(project, ProjectBit.FileName), $$"""{ "name": "Shop", "projectId": "{{Guid.NewGuid()}}" }""");

        if (projectLevel is not null)
        {
            var projects = ProjectSettings.Load(host.Environment);
            projects.SetTelemetry(ProjectKey.Find(project)!, projectLevel);
            Assert.IsTrue(projects.Save());
        }

        Assert.AreEqual(expected, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, project).Level);
    }

    [TestMethod]
    public void TheExamples_Should_BeTheConversationsBitShowsWhileItWorks()
    {
        CollectionAssert.AreEqual(AgentIdeas.All.Select(i => i.Kind).ToArray(), AskIdeas.All.Select(i => i.Kind).ToArray());
        Assert.AreEqual("Run the web app", AskIdeas.PromptOf(AskIdeas.Run));
        Assert.AreEqual("Add a bookings page where customers pick a time slot", AskIdeas.PromptOf(AskIdeas.All.Single(i => i.Kind == "Feature")));
        CollectionAssert.AreEqual(AskIdeas.All.Skip(1).ToArray(), AskIdeas.All.Where(AskIdeas.IsExample).ToArray(), "Only running the app asks nothing made up.");
    }

    [TestMethod]
    [DataRow(null, "en", "fa-IR", "fa")]
    [DataRow(null, "zh-cn", "en-US", "zh")]
    [DataRow(null, "ja", "en-US", "en")]
    [DataRow("sv", "de", "fa-IR", "sv")]
    [DataRow(null, "de", "fa-IR", "de")]
    [DataRow("pt", "pt-br", "it-IT", "en")]
    public void ThePagesLanguage_Should_BeThePickOrVsCodesOrTheComputers(string? picked, string vsCode, string computer, string expected)
    {
        Assert.AreEqual(expected, ExtensionLanguage.Resolve(picked, vsCode, System.Globalization.CultureInfo.GetCultureInfo(computer)));
    }

    [TestMethod]
    public void ThePagesTexts_Should_BeInEveryLanguageWithTheirPlaceholders()
    {
        var resources = new System.Resources.ResourceManager(typeof(ExtensionStrings).FullName!, typeof(ExtensionStrings).Assembly);
        var english = resources.GetResourceSet(System.Globalization.CultureInfo.InvariantCulture, true, false)!.Cast<System.Collections.DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
        var placeholders = new System.Text.RegularExpressions.Regex(@"\{\d+\}");

        Assert.IsNotEmpty(english);

        foreach (var (code, _) in ExtensionLanguage.Supported.Where(l => l.Code is not "en"))
        {
            var translated = resources.GetResourceSet(System.Globalization.CultureInfo.GetCultureInfo(code), true, false)?.Cast<System.Collections.DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);

            Assert.IsNotNull(translated, code);
            CollectionAssert.AreEquivalent(english.Keys.ToArray(), translated.Keys.ToArray(), code);

            foreach (var (key, text) in translated)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"{code}: {key}");
                CollectionAssert.AreEquivalent(placeholders.Matches(key).Select(m => m.Value).ToArray(), placeholders.Matches(text).Select(m => m.Value).ToArray(), $"{code}: {key}");
            }
        }
    }

    [TestMethod]
    public void EveryTextThePagesWrite_Should_BeInTheirResources()
    {
        var resources = new System.Resources.ResourceManager(typeof(ExtensionStrings).FullName!, typeof(ExtensionStrings).Assembly);
        var english = resources.GetResourceSet(System.Globalization.CultureInfo.InvariantCulture, true, false)!.Cast<System.Collections.DictionaryEntry>().Select(e => (string)e.Key).ToHashSet();
        var written = new System.Text.RegularExpressions.Regex(@"\bL\[""([^""]+)""");
        var missing = Directory.EnumerateFiles(Path.Combine(CliSources(), "Bit.Cli", "Extension"), "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".cs", StringComparison.Ordinal))
            .SelectMany(file => written.Matches(File.ReadAllText(file)).Select(m => $"{Path.GetFileName(file)}: {m.Groups[1].Value}"))
            .Concat(AiCatalog.All.Select(ai => $"AiCatalog.cs: {ai.Account}"))
            .Where(found => english.Contains(found[(found.IndexOf(": ", StringComparison.Ordinal) + 2)..]) is false)
            .ToArray();

        Assert.IsEmpty(missing, string.Join(Environment.NewLine, missing));
    }

    [TestMethod]
    public void EveryAi_Should_HaveItsIconAndAWayIntoItsChat()
    {
        var ways = File.ReadAllText(Path.Combine(CliSources(), "VsCode", "src", "ai.ts"));

        foreach (var ai in AiCatalog.All)
        {
            Assert.IsTrue(File.Exists(Path.Combine(CliSources(), "Bit.Cli", "wwwroot", ai.Icon)), ai.Icon);
            Assert.Contains($"'{ai.ExtensionId}'", ways, ai.ExtensionId);
        }

        Assert.AreEqual(AiCatalog.All.Count, AiCatalog.All.Select(ai => ai.Key).Distinct().Count());
    }

    private static string CliSources()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "Bit.Cli", "Extension")) && Directory.Exists(Path.Combine(folder.FullName, "VsCode")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException("bit CLI's sources");
    }

    [TestMethod]
    public void CopilotsChat_Should_BeHiddenUnlessTheUserPickedItOrChoseThemselves()
    {
        var fresh = new VsCodeState { IsKnown = true };

        Assert.IsTrue(AiCatalog.HidesCopilot(null, fresh));
        Assert.IsTrue(AiCatalog.HidesCopilot("claude", fresh));
        Assert.IsFalse(AiCatalog.HidesCopilot("copilot", fresh));
        Assert.IsFalse(AiCatalog.HidesCopilot(null, fresh with { ChatDisabledSet = true }), "The user's own setting stays.");
        Assert.IsFalse(AiCatalog.HidesCopilot(null, new VsCodeState()), "Not before VS Code says what it has.");
    }

    [TestMethod]
    public void TheAi_Should_BeThePickOrElseTheFirstInstalled()
    {
        var unknown = new VsCodeState();
        var withClaude = new VsCodeState { IsKnown = true, Extensions = ["anthropic.claude-code", "openai.chatgpt"] };
        var bare = new VsCodeState { IsKnown = true };
        var noChat = new VsCodeState { IsKnown = true, ChatDisabled = true };

        Assert.IsNull(AiCatalog.Current(null, unknown), "Before VS Code says what it has, nothing is assumed.");
        Assert.AreEqual("codex", AiCatalog.Current("codex", withClaude)?.Key);
        Assert.AreEqual("claude", AiCatalog.Current(null, withClaude)?.Key);
        Assert.AreEqual("copilot", AiCatalog.Current(null, bare)?.Key, "Copilot is built into VS Code.");
        Assert.IsNull(AiCatalog.Current(null, noChat), "With VS Code's chat turned off, Copilot isn't there.");
    }

    [TestMethod]
    public async Task TheHost_Should_AnswerRequestsAndTakeTheExtensionsState()
    {
        var output = new LineWriter();
        var host = new VsCodeHost(output);
        var changes = 0;
        host.Changed += () => changes++;

        var asking = host.RequestAsync("copy", new { text = "Run the app" }, TestContext.CancellationToken);
        var request = JsonSerializer.Deserialize<JsonElement>(await output.Lines.Reader.ReadAsync(TestContext.CancellationToken));

        Assert.AreEqual("request", request.GetProperty("bit").GetString());
        Assert.AreEqual("copy", request.GetProperty("method").GetString());
        Assert.AreEqual("Run the app", request.GetProperty("params").GetProperty("text").GetString());

        host.Receive("not json");
        host.Receive($$$"""{"bit":"response","id":{{{request.GetProperty("id").GetInt32()}}},"result":{"copied":true}}""");
        Assert.IsTrue((await asking)!.Value.GetProperty("copied").GetBoolean());

        host.Receive("""{"bit":"state","isKnown":true,"uriScheme":"vscode-insiders","telemetryLevel":"error","extensions":["anthropic.claude-code"]}""");
        host.Receive("""{"bit":"theme","kind":"vscode-light","vars":{"--vscode-foreground":"#333333"}}""");

        Assert.AreEqual(2, changes);
        Assert.AreEqual("vscode-insiders", host.State.UriScheme);
        Assert.IsTrue(host.State.Has("Anthropic.claude-code"));
        Assert.IsFalse(host.Theme.IsDark);
        Assert.AreEqual("#333333", host.Theme.Vars["--vscode-foreground"]);
    }

    /// <summary>The pages answer only the extension that started them: the address with the run's token, on this computer.</summary>
    [TestMethod]
    public async Task ThePages_Should_ServeOnlyTheirTokensAddressAndLetVsCodeFrameThem()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(project, ProjectBit.FileName), """{ "template": "bit-bp", "version": "11.1.0", "name": "Shop" }""");
        var input = new LineReader();
        var output = new LineWriter();

        var serving = ExtensionServer.RunAsync(host.Services, project, null, input, output, TestContext.CancellationToken, frameAncestor: "http://localhost:6198");
        var ready = JsonSerializer.Deserialize<JsonElement>(await output.Lines.Reader.ReadAsync(TestContext.CancellationToken));
        var url = new Uri(ready.GetProperty("url").GetString()!);

        using var http = new HttpClient();
        using var home = await http.GetAsync(new Uri(url, "home"), TestContext.CancellationToken);
        var html = await home.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, home.StatusCode);
        StringAssert.Contains(html, "<h1");
        StringAssert.Contains(html, "Shop");
        Assert.IsFalse(home.Headers.Contains("X-Frame-Options"), "VS Code's webviews frame the pages.");
        StringAssert.Contains(string.Join(' ', home.Headers.GetValues("Content-Security-Policy")), "vscode-webview:");
        StringAssert.Contains(string.Join(' ', home.Headers.GetValues("Content-Security-Policy")), "http://localhost:6198", "The Workbench that shows the pages frames them too.");
        Assert.IsFalse(ExtensionServer.IsLocalOrigin("https://attacker.example"), "Only a page on this computer may frame them.");

        using var withoutToken = await http.GetAsync(new Uri(url, "/home"), TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, withoutToken.StatusCode);

        using var otherHost = new HttpRequestMessage(HttpMethod.Get, new Uri(url, "home"));
        otherHost.Headers.Host = "attacker.example";
        using var rebound = await http.SendAsync(otherHost, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, rebound.StatusCode, "A page reached through another name is refused.");

        input.Complete();
        Assert.AreEqual(CliApp.ExitOk, await serving.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
    }

    /// <summary>
    /// The extension tells bit VS Code's telemetry setting, which bit keeps for every bit on this computer: below all it turns
    /// bit's off in a terminal too, and back at all bit follows its own settings again.
    /// </summary>
    [TestMethod]
    public async Task VsCodesTelemetrySetting_Should_BeKeptForEveryBit()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(project, ProjectBit.FileName), """{ "template": "bit-bp", "version": "11.1.0", "name": "Shop" }""");
        var input = new LineReader();
        var output = new LineWriter();

        var serving = ExtensionServer.RunAsync(host.Services, project, null, input, output, TestContext.CancellationToken);
        await output.Lines.Reader.ReadAsync(TestContext.CancellationToken);

        async Task<bool> SavedAsync(bool off)
        {
            for (var i = 0; i < 100 && CliSettings.Load(host.Environment).VsCodeTelemetryOff != off; i++)
                await Task.Delay(100, TestContext.CancellationToken);

            return CliSettings.Load(host.Environment).VsCodeTelemetryOff == off;
        }

        input.Send("""{"bit":"state","isKnown":true,"telemetryLevel":"off"}""");
        Assert.IsTrue(await SavedAsync(true));
        Assert.AreEqual(TelemetryDecision.VsCodeReason, TelemetryDecision.Resolve(host.Environment, CliSettings.Load(host.Environment), canSend: true, project).Reason);

        input.Send("""{"bit":"state","isKnown":true,"telemetryLevel":"all"}""");
        Assert.IsTrue(await SavedAsync(false));

        input.Complete();
        Assert.AreEqual(CliApp.ExitOk, await serving.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Workbenches_Should_BeTheProjectsOnesThatRun()
    {
        using var host = new TestHost();
        var clone = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        var gitDir = Directory.CreateDirectory(Path.Combine(clone, ".git")).FullName;
        File.WriteAllText(Path.Combine(gitDir, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(clone, ProjectBit.FileName), """{ "name": "Shop" }""");
        var folder = Directory.CreateDirectory(Path.Combine(host.Home, ".bitplatform", "workbenches")).FullName;

        void Register(int port, int processId, string commonDir) => File.WriteAllText(Path.Combine(folder, $"{port}.json"), JsonSerializer.Serialize(new
        {
            port,
            url = $"http://localhost:{port}",
            processId,
            gitCommonDir = commonDir.Replace('\\', '/'),
            workingTree = clone.Replace('\\', '/')
        }));

        Register(6031, Environment.ProcessId, gitDir);
        Register(6032, int.MaxValue, gitDir);
        Register(6033, Environment.ProcessId, Path.Combine(host.WorkingDirectory, "other", ".git"));

        var answers = new Dictionary<string, string>
        {
            ["/api/workbench"] = $$"""{"workingTree":{{JsonSerializer.Serialize(clone)}},"processId":{{Environment.ProcessId}}}""",
            ["/api/boards"] = """[{"id":"payments","title":"Payment providers","kind":"comparison","group":"Comparisons","iconName":"Money","version":{"number":2,"at":"2026-12-08T10:00:00Z","note":"Fees read again"}}]""",
            ["/api/pages"] = """[{"key":"orders","title":"Orders","group":"Your app's pages","status":"inreview"}]""",
            ["/api/progress"] = $$"""[{"id":"a1","page":"/progress/a1","title":"Bookings page","status":"working","needsYou":1,"workingTree":{{JsonSerializer.Serialize(clone.Replace('\\', '/'))}}}]"""
        };
        var workbenchAnswers = new Answers(answers);
        using var http = new HttpClient(workbenchAnswers);
        var project = new ExtensionProject(host.Services, clone);

        var found = await new WorkbenchFinder(host.Services, project, http).FindAsync(TestContext.CancellationToken);

        var workbench = found.Single();
        Assert.AreEqual("http://localhost:6031", workbench.Url);
        Assert.IsTrue(workbench.IsThisFolder);
        Assert.AreEqual("main", workbench.Branch);
        Assert.AreEqual(2, workbench.Boards.Single().Version!.Number);
        Assert.AreEqual("Comparisons", workbench.Boards.Single().Group, "A board comes in the group its Workbench lists it under.");
        CollectionAssert.AreEqual(new[] { ExtensionLanguage.Current }, workbenchAnswers.Languages.ToArray(), "The Workbench answers in the pages' language.");
        Assert.AreEqual("In review", workbench.Pages.Single().StatusText);
        Assert.AreEqual(1, workbench.Tasks.Single().NeedsYou);
        Assert.IsFalse(File.Exists(Path.Combine(folder, "6032.json")), "The file of a Workbench whose process is gone is deleted.");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "6033.json")), "Another project's Workbench is left alone.");
    }

    [TestMethod]
    public async Task AWorkbench_Should_BeRememberedWithItsTasksBoardsAndPages_ForWhenItDoesntRun()
    {
        using var host = new TestHost();
        var clone = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(clone, ".git")).FullName, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(clone, ProjectBit.FileName), """{ "name": "Shop" }""");
        var folder = Directory.CreateDirectory(Path.Combine(host.Home, ".bitplatform", "workbenches")).FullName;
        var registration = Path.Combine(folder, "6031.json");
        File.WriteAllText(registration, JsonSerializer.Serialize(new { port = 6031, url = "http://localhost:6031", processId = Environment.ProcessId, gitCommonDir = Path.Combine(clone, ".git").Replace('\\', '/'), workingTree = clone.Replace('\\', '/') }));
        var answers = new Dictionary<string, string>
        {
            ["/api/workbench"] = "{}",
            ["/api/boards"] = """[{"id":"payments","title":"Payment providers","kind":"comparison"}]""",
            ["/api/pages"] = """[{"key":"orders","title":"Orders","status":"draft"}]""",
            ["/api/progress"] = $$"""[{"id":"a1","page":"/progress/a1","title":"Bookings page","status":"working","needsYou":0,"steps":{"done":1,"total":8},"workingTree":{{JsonSerializer.Serialize(clone.Replace('\\', '/'))}}}]"""
        };
        using var http = new HttpClient(new Answers(answers));
        var project = new ExtensionProject(host.Services, clone);
        var finder = new WorkbenchFinder(host.Services, project, http);

        Assert.IsEmpty(finder.Stopped([]), "Nothing is known before bit sees it run.");
        Assert.IsTrue(finder.HasAny(), "One that runs leads the pages before bit has read it.");
        Assert.IsTrue(await finder.IsUpAsync("http://localhost:6031", TestContext.CancellationToken));
        var running = await finder.FindAsync(TestContext.CancellationToken);
        Assert.IsEmpty(finder.Stopped(running), "A Workbench that runs isn't listed as stopped too.");

        var progress = answers["/api/progress"];
        answers["/api/progress"] = "[]";
        Assert.IsEmpty((await finder.FindAsync(TestContext.CancellationToken)).Single().Tasks, "Progress that came empty is empty.");
        answers["/api/progress"] = progress;
        await finder.FindAsync(TestContext.CancellationToken);
        answers.Remove("/api/progress");
        Assert.AreEqual("Bookings page", (await finder.FindAsync(TestContext.CancellationToken)).Single().Tasks.Single().Title,
            "Progress that didn't come, such as past its timeout, is what bit last read, not an empty list.");

        File.Delete(registration);
        answers.Clear();
        var stopped = new WorkbenchFinder(host.Services, new ExtensionProject(host.Services, clone), http);

        Assert.IsEmpty(await stopped.FindAsync(TestContext.CancellationToken));
        Assert.IsFalse(await stopped.IsUpAsync("http://localhost:6031", TestContext.CancellationToken), "A Workbench that stopped since the last look is caught before its page opens.");
        var known = stopped.Stopped([]).Single();
        Assert.IsTrue(stopped.HasAny(), "One that ran before still leads the pages.");
        Assert.AreEqual("shop", known.Name);
        Assert.IsTrue(known.IsThisFolder);
        Assert.AreEqual("Payment providers", known.Boards.Single().Title);
        Assert.AreEqual("Orders", known.Pages.Single().Title);
        Assert.AreEqual("Bookings page", known.Tasks.Single().Title, "Its Progress stays in the list too, not only its boards and pages (bitfabric#826).");
        Assert.AreEqual(new WorkbenchTaskSteps(1, 8), known.Tasks.Single().Steps);

        var worktree = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop.Worktrees", "reminders")).FullName;
        var fromTheWorktree = new WorkbenchFinder(host.Services, new ExtensionProject(host.Services, worktree), http);
        Assert.IsEmpty(fromTheWorktree.Stopped([]), "Another project's Workbench isn't listed: this folder has no git of the shop's.");
        Directory.Delete(clone, recursive: true);
        Assert.IsEmpty(stopped.Stopped([]), "The Workbench of a folder that's gone, such as a worktree removed after its merge, is forgotten.");
        Assert.IsFalse(stopped.HasAny());
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(folder, "known")));
    }

    [TestMethod]
    public async Task EveryWindow_Should_ListEveryProgressTaskOfTheProject_RunningOrNot()
    {
        using var host = new TestHost();
        var clone = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        var gitDir = Directory.CreateDirectory(Path.Combine(clone, ".git")).FullName;
        File.WriteAllText(Path.Combine(gitDir, "HEAD"), "ref: refs/heads/main\n");

        string Worktree(string name)
        {
            var worktree = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop.Worktrees", name)).FullName;
            var worktreeGitDir = Directory.CreateDirectory(Path.Combine(gitDir, "worktrees", name)).FullName;
            File.WriteAllText(Path.Combine(worktreeGitDir, "HEAD"), $"ref: refs/heads/feat/{name}\n");
            File.WriteAllText(Path.Combine(worktreeGitDir, "commondir"), "../..\n");
            File.WriteAllText(Path.Combine(worktree, ".git"), $"gitdir: {worktreeGitDir.Replace('\\', '/')}\n");
            return worktree;
        }

        var bookings = Worktree("bookings");
        var reminders = Worktree("reminders");
        var invoices = Worktree("invoices");
        static string Json(string path) => JsonSerializer.Serialize(path.Replace('\\', '/'));

        // The main clone's Workbench runs, with the tasks of a chat in the clone and of one in the bookings worktree, and an
        // older task of the same name as the bookings one's, which waits for an answer.
        var folder = Directory.CreateDirectory(Path.Combine(host.Home, ".bitplatform", "workbenches")).FullName;
        File.WriteAllText(Path.Combine(folder, "6031.json"), JsonSerializer.Serialize(new { port = 6031, url = "http://localhost:6031", processId = Environment.ProcessId, gitCommonDir = gitDir.Replace('\\', '/'), workingTree = clone.Replace('\\', '/') }));
        var answers = new Dictionary<string, string>
        {
            ["/api/workbench"] = "{}",
            ["/api/boards"] = "[]",
            ["/api/pages"] = "[]",
            ["/api/progress"] = $$"""
                [{"id":"a1","page":"/progress/a1","title":"Port the old app","status":"working","needsYou":0,"updatedAt":"2026-12-17T10:00:00Z","workingTree":{{Json(bookings)}}},
                 {"id":"a2","page":"/progress/a2","title":"First deployment","status":"done","needsYou":0,"updatedAt":"2026-12-10T10:00:00Z","workingTree":{{Json(clone)}}},
                 {"id":"a3","page":"/progress/a3","title":"port the old app","status":"working","needsYou":1,"updatedAt":"2026-12-01T10:00:00Z","workingTree":{{Json(clone)}}}]
                """
        };
        using var http = new HttpClient(new Answers(answers));

        // The reminders worktree's own Workbench ran once and stopped, with a task of its own and two of the same names as
        // the running one's: an older "Port the old app" and a newer "First deployment".
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "known")).FullName, "reminders.json"), $$"""
            {"workingTree":{{Json(reminders)}},"gitCommonDir":{{Json(gitDir)}},"boards":[],"pages":[],
             "tasks":[{"id":"b1","page":"/progress/b1","title":"Reminders by SMS","status":"working","needsYou":1,"updatedAt":"2026-12-16T10:00:00Z","workingTree":{{Json(reminders)}}},
                      {"id":"b2","page":"/progress/b2","title":"Port the old app","status":"working","needsYou":0,"updatedAt":"2026-12-15T10:00:00Z","workingTree":{{Json(reminders)}}},
                      {"id":"b3","page":"/progress/b3","title":"first deployment ","status":"working","needsYou":0,"updatedAt":"2026-12-12T10:00:00Z","workingTree":{{Json(reminders)}}}]}
            """);

        foreach (var window in new[] { clone, bookings, reminders, invoices })
        {
            var finder = new WorkbenchFinder(host.Services, new ExtensionProject(host.Services, window), http);
            var running = await finder.FindAsync(TestContext.CancellationToken);
            var tasks = WorkbenchFinder.AllTasks(running, finder.Stopped(running));

            CollectionAssert.AreEquivalent(new[] { "a1", "a3", "b1", "b3" }, tasks.Select(t => t.Task.Id).ToArray(),
                $"A window on {Path.GetFileName(window)} lists every task of the project, whichever worktree it works in, and a name two of them have as the newer one's tasks, every one of them (bitfabric#826).");
            Assert.IsNull(tasks.Single(t => t.Task.Id == "b1").Running, "The stopped Workbench's task is listed, faded.");
            Assert.IsNull(tasks.Single(t => t.Task.Id == "b3").Running, "The newer of two tasks of the same name is listed, even when its Workbench has stopped.");
            Assert.AreEqual("http://localhost:6031", tasks.Single(t => t.Task.Id == "a1").Running?.Url, "A running Workbench's task opens on it.");
            Assert.AreEqual("feat/reminders", finder.Stopped(running).Single().Branch, "The stopped Workbench's branch, which the AI is asked to start its Workbench on.");
        }
    }

    [TestMethod]
    public void TheSameBoardOnTwoWorkbenches_Should_BeListedOnce_AsItsNewerVersion()
    {
        var running = new RunningWorkbench("http://localhost:6031", null, "main", true, [], [], []);
        WorkbenchBoard Board(string id, int version, string at) => new(id, id, null, "comparison", null, new(version, DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), null), "Comparisons");

        var boards = WorkbenchFinder.NewestBoards<RunningWorkbench?>(
        [
            (running, Board("payments", 1, "2026-12-10T10:00:00Z")),
            (running, Board("orders", 3, "2026-12-11T10:00:00Z")),
            (null, Board("payments", 2, "2026-12-15T10:00:00Z")),
            (null, Board("orders", 2, "2026-12-09T10:00:00Z"))
        ]);

        CollectionAssert.AreEqual(new[] { "payments", "orders" }, boards.Select(b => b.Board.Id).ToArray(), "Each board once, in the order the Workbenches list them.");
        Assert.AreEqual(2, boards[0].Board.Version!.Number, "The payments board of the other branch is newer (bitfabric#826).");
        Assert.IsNull(boards[0].Source, "It opens on its own Workbench, faded while that one is stopped.");
        Assert.AreEqual(3, boards[1].Board.Version!.Number);
        Assert.AreSame(running, boards[1].Source);
    }

    [TestMethod]
    public async Task Ask_Should_OnlyOpenTheAisChat_AndShowWhatToWriteThere()
    {
        using var host = new TestHost();
        var output = new LineWriter();
        var vsCode = new VsCodeHost(output);
        vsCode.Receive("""{"bit":"state","isKnown":true,"extensions":["anthropic.claude-code"]}""");
        var project = new ExtensionProject(host.Services, Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName) { PickedAi = "claude" };
        var actions = new ExtensionActions(host.Services, vsCode, project, null!);
        var notes = new List<AskNote>();
        actions.AskNoteShown += notes.Add;

        var asking = actions.AskAsync("Add a bookings page where customers pick a time slot", isExample: true);
        var request = await AnswerAsync(output, vsCode, """{"opened":true}""");
        await asking;

        Assert.AreEqual("openChat", request.GetProperty("method").GetString());
        Assert.AreEqual("anthropic.claude-code", request.GetProperty("params").GetProperty("id").GetString());
        Assert.IsFalse(request.GetProperty("params").TryGetProperty("prompt", out _), "bit never hands the AI's chat a prompt.");
        Assert.IsFalse(output.Lines.Reader.TryRead(out var more), $"Nothing else is asked of VS Code, the clipboard included: {more}");
        Assert.AreEqual(new AskNote(AskNoteKind.Example, "Add a bookings page where customers pick a time slot", ChatOpened: true), notes.Single());
    }

    [TestMethod]
    public async Task YourOwnModel_Should_MakeCopilotYourAi_AndOpenVsCodesLanguageModels()
    {
        using var host = new TestHost();
        var output = new LineWriter();
        var vsCode = new VsCodeHost(output);
        vsCode.Receive("""{"bit":"state","isKnown":true,"chatDisabled":true,"extensions":["anthropic.claude-code"]}""");
        var project = new ExtensionProject(host.Services, Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName) { PickedAi = "claude" };
        var actions = new ExtensionActions(host.Services, vsCode, project, null!);

        var adding = actions.AddOwnModelAsync();
        var setting = await AnswerAsync(output, vsCode, """{"changed":true}""");
        var command = await AnswerAsync(output, vsCode, """{"ran":true}""");
        await adding;

        Assert.AreEqual("setting", setting.GetProperty("method").GetString());
        Assert.AreEqual("chat.disableAIFeatures", setting.GetProperty("params").GetProperty("section").GetString());
        Assert.IsFalse(setting.GetProperty("params").GetProperty("value").GetBoolean(), "Copilot's chat comes back.");
        Assert.AreEqual("command", command.GetProperty("method").GetString());
        Assert.AreEqual("workbench.action.chat.manage", command.GetProperty("params").GetProperty("command").GetString());
        Assert.AreEqual("copilot", project.PickedAi);
    }

    [TestMethod]
    public async Task WhatToAskForAStoppedWorkbenchsBoard_Should_BeCopiedWithANote_UntilTheUserTurnsTheNoteOff()
    {
        using var host = new TestHost();
        var output = new LineWriter();
        var vsCode = new VsCodeHost(output);
        var project = new ExtensionProject(host.Services, Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName);
        var actions = new ExtensionActions(host.Services, vsCode, project, null!);
        var notes = new List<AskNote>();
        actions.AskNoteShown += notes.Add;

        async Task CopyAsync()
        {
            var copying = actions.CopyForWorkbenchAsync("Open the board “Payment providers”");
            var request = await AnswerAsync(output, vsCode, """{"copied":true}""");
            await copying;

            Assert.AreEqual("copy", request.GetProperty("method").GetString());
            Assert.AreEqual("Open the board “Payment providers”", request.GetProperty("params").GetProperty("text").GetString(), "What to ask the AI is copied, not only the name.");
        }

        await CopyAsync();
        Assert.AreEqual(new AskNote(AskNoteKind.Workbench, "Open the board “Payment providers”"), notes.Single());

        var deleting = actions.CopyForWorkbenchAsync("Delete the board “Payment providers”", AskNoteKind.Delete);
        Assert.AreEqual("Delete the board “Payment providers”", (await AnswerAsync(output, vsCode, """{"copied":true}""")).GetProperty("params").GetProperty("text").GetString());
        await deleting;
        Assert.AreEqual(new AskNote(AskNoteKind.Delete, "Delete the board “Payment providers”"), notes[^1], "Deleting is the AI's: bit copies what to ask it.");
        notes.Clear();

        project.WorkbenchCopyNoteHidden = true;
        await CopyAsync();
        Assert.IsEmpty(notes, "Don't show this again holds.");
        Assert.IsTrue(CliSettings.Load(host.Environment).WorkbenchCopyNoteHidden, "It is kept on this computer, for every project.");
    }

    /// <summary>Answers the next request bit sends VS Code with <paramref name="result"/>, and returns that request.</summary>
    private async Task<JsonElement> AnswerAsync(LineWriter output, VsCodeHost vsCode, string result)
    {
        var request = JsonSerializer.Deserialize<JsonElement>(await output.Lines.Reader.ReadAsync(TestContext.CancellationToken));
        vsCode.Receive($$"""{"bit":"response","id":{{request.GetProperty("id").GetInt32()}},"result":{{result}}}""");
        return request;
    }

    [TestMethod]
    public async Task BitsOwnExtension_Should_BeInstalledWhenBitCarriesAnotherBuildOfIt()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = ProjectContext.At(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName, "Shop");
        host.Services.VsCodeExtension = Vsix(host, "0.1.0");
        var code = typeof(ExtensionTests).Assembly.Location;
        var name = Path.GetFileNameWithoutExtension(code);
        host.Runner.Executables["code"] = code;
        host.Runner.On(name, "--list-extensions", _ => new ProcessResult { ExitCode = 0, Output = "ms-dotnettools.csharp\nbitfoundation.bit" });
        host.Runner.On(name, "--install-extension", _ => new ProcessResult { ExitCode = 0 });
        int Installs() => host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "--install-extension");

        var first = await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, TestContext.CancellationToken);

        Assert.AreEqual("Updated bit's VS Code extension", first.Title, "VS Code has one bit didn't install, so it may be of another build.");
        CollectionAssert.AreEqual(new[] { "--install-extension", host.Services.VsCodeExtension, "--force" }, host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() is "--install-extension").Arguments.ToArray());

        await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, TestContext.CancellationToken);
        Assert.AreEqual(1, Installs(), "The build VS Code has already isn't installed again.");

        File.Delete(host.Services.VsCodeExtension);
        host.Services.VsCodeExtension = Vsix(host, "0.1.0", build: "a newer build");
        await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, TestContext.CancellationToken);
        Assert.AreEqual(2, Installs(), "A newer bit carries another build of the same version, which VS Code gets.");
    }

    private static string Vsix(TestHost host, string version, string build = "")
    {
        var path = Path.Combine(host.Root, "bit.vsix");

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("extension/package.json").Open());
        writer.Write($$"""{ "name": "bit", "publisher": "bitfoundation", "version": "{{version}}", "description": "{{build}}" }""");

        return path;
    }

    [TestMethod]
    public void TheLog_Should_BeNamedWithTheGregorianDate_WhenThePagesAreInPersian()
    {
        var folder = Directory.CreateTempSubdirectory("bit-cli-log-").FullName;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fa-IR");
            using (var log = new CliLog(folder, "extension-serve"))
                log.Write("started");

            StringAssert.StartsWith(Path.GetFileName(Directory.GetFiles(folder).Single()), $"extension-serve-{DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)}-");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public async Task TheAnnouncement_Should_ComeInThePagesLanguage_AndShowNothingWhenThereIsNone()
    {
        var asked = new List<string>();
        var clock = new Clock(DateTimeOffset.Parse("2026-12-09T10:00:00Z"));
        var bodies = new Dictionary<string, (HttpStatusCode Status, string Body)>
        {
            ["fa"] = (HttpStatusCode.OK, """{ "markdown": "### پیشنهاد", "culture": "fa", "updatedAt": "2026-12-09T09:00:00Z" }"""),
            ["de"] = (HttpStatusCode.NoContent, ""),
            ["sv"] = (HttpStatusCode.OK, "not json")
        };
        var announcement = new ExtensionAnnouncement
        {
            Clock = clock,
            Http = new Respond(request =>
            {
                asked.Add(request.RequestUri!.PathAndQuery);
                var culture = request.RequestUri.Query.Split('=')[1];
                return bodies.TryGetValue(culture, out var answer)
                    ? new HttpResponseMessage(answer.Status) { Content = new StringContent(answer.Body, Encoding.UTF8, "application/json") }
                    : throw new HttpRequestException("offline");
            })
        };

        Assert.AreEqual("### پیشنهاد", await announcement.GetAsync("fa"));
        Assert.IsNull(await announcement.GetAsync("de"));
        Assert.IsNull(await announcement.GetAsync("sv"));
        Assert.IsNull(await announcement.GetAsync("en"));
        Assert.AreEqual("/api/v1/Announcement/Current?culture=fa", asked[0]);

        bodies["fa"] = (HttpStatusCode.OK, """{ "markdown": "### دیگری" }""");
        Assert.AreEqual("### پیشنهاد", await announcement.GetAsync("fa"));

        clock.Advance(ExtensionAnnouncement.Fresh);
        Assert.AreEqual("### دیگری", await announcement.GetAsync("fa"));
        Assert.AreEqual(5, asked.Count);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan by) => now += by;
    }

    private sealed class Respond(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(answer(request));
    }

    private sealed class Answers(Dictionary<string, string> answers) : HttpMessageHandler
    {
        /// <summary>The languages bit asked the Workbench to answer in.</summary>
        public HashSet<string> Languages { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Languages.UnionWith(request.Headers.AcceptLanguage.Select(language => language.Value));
            var found = request.RequestUri!.Port == 6031 && answers.TryGetValue(request.RequestUri.AbsolutePath, out var body);

            return Task.FromResult(found
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answers[request.RequestUri.AbsolutePath], Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    /// <summary>bit's side of the extension's standard input, a line at a time until it is completed.</summary>
    private sealed class LineReader : TextReader
    {
        private readonly Channel<string> lines = Channel.CreateUnbounded<string>();

        public void Complete() => lines.Writer.Complete();

        public void Send(string line) => lines.Writer.TryWrite(line);

        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await lines.Reader.ReadAsync(cancellationToken);
            }
            catch (ChannelClosedException)
            {
                return null;
            }
        }
    }

    /// <summary>What bit writes for the extension, a line at a time.</summary>
    private sealed class LineWriter : TextWriter
    {
        private readonly StringBuilder line = new();

        public Channel<string> Lines { get; } = Channel.CreateUnbounded<string>();

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value)
        {
            if (value is '\n')
            {
                Lines.Writer.TryWrite(line.ToString().TrimEnd('\r'));
                line.Clear();
            }
            else
            {
                line.Append(value);
            }
        }
    }
}
