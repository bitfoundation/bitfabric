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
    [DataRow("off", "all", TelemetryLevel.Off)]
    [DataRow("errors", "all", TelemetryLevel.Errors)]
    [DataRow("all", null, TelemetryLevel.Errors)]
    [DataRow("errors", "off", TelemetryLevel.Off)]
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

        var serving = ExtensionServer.RunAsync(host.Services, project, null, input, output, TestContext.CancellationToken);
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

        using var withoutToken = await http.GetAsync(new Uri(url, "/home"), TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, withoutToken.StatusCode);

        using var otherHost = new HttpRequestMessage(HttpMethod.Get, new Uri(url, "home"));
        otherHost.Headers.Host = "attacker.example";
        using var rebound = await http.SendAsync(otherHost, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, rebound.StatusCode, "A page reached through another name is refused.");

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
            ["/api/boards"] = """[{"id":"payments","title":"Payment providers","kind":"comparison","iconName":"Money","version":{"number":2,"at":"2026-12-08T10:00:00Z","note":"Fees read again"}}]""",
            ["/api/pages"] = """[{"key":"orders","title":"Orders","group":"Your app's pages","status":"inreview"}]""",
            ["/api/progress"] = $$"""[{"id":"a1","page":"/progress/a1","title":"Bookings page","status":"working","needsYou":1,"workingTree":{{JsonSerializer.Serialize(clone.Replace('\\', '/'))}}}]"""
        };
        using var http = new HttpClient(new Answers(answers));
        var project = new ExtensionProject(host.Services, clone);

        var found = await new WorkbenchFinder(host.Services, project, http).FindAsync(TestContext.CancellationToken);

        var workbench = found.Single();
        Assert.AreEqual("http://localhost:6031", workbench.Url);
        Assert.IsTrue(workbench.IsThisFolder);
        Assert.AreEqual("main", workbench.Branch);
        Assert.AreEqual(2, workbench.Boards.Single().Version!.Number);
        Assert.AreEqual("In review", workbench.Pages.Single().StatusText);
        Assert.AreEqual(1, workbench.Tasks.Single().NeedsYou);
        Assert.IsFalse(File.Exists(Path.Combine(folder, "6032.json")), "The file of a Workbench whose process is gone is deleted.");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "6033.json")), "Another project's Workbench is left alone.");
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
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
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
