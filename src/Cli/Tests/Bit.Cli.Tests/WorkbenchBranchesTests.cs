using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Bit.Cli.Extension;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

/// <summary>The boards and pages of every branch of a project, read from git without checking it out (bitfabric#826).</summary>
[TestClass]
public class WorkbenchBranchesTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ACatalog_Should_BeReadAsTheWorkbenchListsIt()
    {
        var constants = new Dictionary<string, string>
        {
            ["DocsStartBoard.Id"] = "docs-start",
            ["PaymentsBoard.Id"] = "payments",
            ["PaymentsFacts.Title"] = "Payment providers",
            ["PaymentsFacts.Summary"] = "Stripe, PayPal and a bank transfer, weighed side by side.",
            ["ActivityLogHost.PageKey"] = "activity-log"
        };
        var strings = WorkbenchCatalogSource.Strings(Resx(english));
        string Text(string key) => strings.GetValueOrDefault(key) ?? key;

        var boardEntries = WorkbenchCatalogSource.Entries(BoardCatalog(payments: true));
        var pageEntries = WorkbenchCatalogSource.Entries(PageCatalog);

        CollectionAssert.AreEquivalent(constants.Keys.ToArray(), WorkbenchCatalogSource.References(boardEntries.Concat(pageEntries)).ToArray(),
            "The constants the entries name, and none of the Workbench's own types such as BitIconName.");

        var boards = WorkbenchCatalogSource.Boards(boardEntries, Text, constants.GetValueOrDefault);

        CollectionAssert.AreEqual(new[] { "deploy", "payments", "docs-start" }, boards.Select(b => b.Id).ToArray(), "By kind, as /api/boards lists them: how it works, comparisons, then the guides.");
        Assert.AreEqual("Deploy", boards[0].Title);
        Assert.AreEqual("How it works", boards[0].Group);
        Assert.AreEqual(2, boards[0].Version!.Number, "Its current version is its highest.");
        Assert.AreEqual(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(1)), boards[0].Version!.At);
        Assert.AreEqual("Payment providers", boards[1].Title, "A constant's value, which the localizer gives back as it is.");
        Assert.AreEqual("comparison", boards[1].Kind, "A kind given by name.");
        Assert.AreEqual("Comparisons", boards[1].Group);
        Assert.AreEqual("Who the guides are for, (and why)", boards[2].Summary, "A string with a comma and brackets in it.");
        Assert.AreEqual("guide", boards[2].Kind);

        var pages = WorkbenchCatalogSource.Pages(pageEntries, Text, constants.GetValueOrDefault);

        CollectionAssert.AreEqual(new[] { "theme", "activity-log" }, pages.Select(p => p.Key).ToArray(), "The pages, not their switches, and one in a preprocessor block too.");
        Assert.AreEqual("Theme", pages[0].Title);
        Assert.AreEqual("Design system", pages[0].Group);
        Assert.AreEqual("Activity log", pages[1].Title);
        Assert.IsNull(pages[1].Status, "A review status isn't in git.");
    }

    [TestMethod]
    public async Task EveryBranch_Should_ListItsBoardsAndPages_TheOnesOnlyOnOriginIncluded()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var origin = Path.Combine(host.WorkingDirectory, "origin.git");
        var author = Path.Combine(host.WorkingDirectory, "author");
        var shop = Path.Combine(host.WorkingDirectory, "shop");

        await GitAsync(host, host.WorkingDirectory, "init", "--bare", "-b", "main", origin);
        await GitAsync(host, host.WorkingDirectory, "init", "-b", "main", author);
        WriteWorkbench(author, payments: false);
        await GitAsync(host, author, "add", "-A");
        await GitAsync(host, author, "commit", "-m", "The Workbench");
        await GitAsync(host, author, "remote", "add", "origin", origin);
        await GitAsync(host, author, "push", "origin", "main");
        await GitAsync(host, host.WorkingDirectory, "clone", origin, shop);

        // A teammate pushes a branch after the clone, so only a fetch brings it here.
        await GitAsync(host, author, "checkout", "-b", "feature/payments");
        WriteWorkbench(author, payments: true);
        await GitAsync(host, author, "add", "-A");
        await GitAsync(host, author, "commit", "-m", "The payments board");
        await GitAsync(host, author, "push", "origin", "feature/payments");

        // As though nothing fetched lately, here or in another window.
        File.Delete(Path.Combine(shop, ".git", "FETCH_HEAD"));

        var reader = new WorkbenchBranches(host.Services, new ExtensionProject(host.Services, shop));
        await reader.ReadAsync(TestContext.CancellationToken);
        await reader.Fetching;
        var branches = await reader.ReadAsync(TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "main", "origin/feature/payments" }, branches.Select(b => b.Name).ToArray(),
            "The branch the folder has, then the one only on origin, which the extension fetched; origin/main is the same commit as main.");

        var main = branches[0];
        Assert.IsTrue(WorkbenchFinder.SameFolder(shop, main.WorkingTree), "main is checked out in the window's folder.");
        CollectionAssert.AreEqual(new[] { "deploy", "docs-start" }, main.Boards.Select(b => b.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "theme", "activity-log" }, main.Pages.Select(p => p.Key).ToArray());
        Assert.AreEqual("Start here", main.Boards[1].Title);

        var feature = branches[1];
        Assert.IsNull(feature.WorkingTree, "No folder has it checked out.");
        Assert.IsFalse(feature.IsLocal);
        CollectionAssert.AreEqual(new[] { "deploy", "payments", "docs-start" }, feature.Boards.Select(b => b.Id).ToArray());
        Assert.AreEqual("Payment providers", feature.Boards[1].Title, "A constant the catalog names, read from the branch's code.");

        var newest = WorkbenchFinder.NewestBoards(branches.SelectMany(b => b.Boards.Select(board => (Source: b.Name, Board: board))));
        Assert.AreEqual("origin/feature/payments", newest.Single(x => x.Board.Id == "deploy").Source, "The deploy board is newer on the branch.");
        Assert.AreEqual("main", newest.Single(x => x.Board.Id == "docs-start").Source, "On a tie, the branch listed first.");

        var running = new RunningWorkbench("http://localhost:6031", shop, "main", true, [], [], []);
        CollectionAssert.AreEqual(new[] { "origin/feature/payments" }, WorkbenchBranches.Besides(branches, [running]).Select(b => b.Name).ToArray(),
            "A branch whose folder runs its Workbench is left to that Workbench, which has even what isn't committed.");

        var culture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fa");
            var inPersian = await reader.ReadAsync(TestContext.CancellationToken);

            Assert.AreEqual("انتشار", inPersian[0].Boards[0].Title, "In the extension's language.");
            Assert.AreEqual("Start here", inPersian[0].Boards[1].Title, "In English where the language has no text for it.");
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [TestMethod]
    public void AnEntryCutOffMidway_Should_BeSkipped_AndTheOthersRead()
    {
        var entries = WorkbenchCatalogSource.Entries("""
            public static class WorkbenchBoardCatalog
            {
                private static IEnumerable<WorkbenchBoard> Build() =>
                [
                    new("deploy", nameof(WorkbenchStrings.DeployBoardTitle)),
                    new("orders"
            """);

        CollectionAssert.AreEqual(new[] { "deploy" }, WorkbenchCatalogSource.Boards(entries, key => key, _ => null).Select(b => b.Id).ToArray(),
            "A commit made while an entry was being written still lists the entries before it.");
    }

    [TestMethod]
    public async Task AGitReadThatFails_Should_LeaveTheBranchesAsLastRead_AndBeTriedAgain()
    {
        using var host = new TestHost();
        var shop = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        Directory.CreateDirectory(Path.Combine(shop, ".git"));

        var commit = "c1";
        string? failing = null;
        var objects = new Dictionary<string, string>
        {
            ["src/Workbench"] = "{0}-tree tree",
            ["src/Workbench/Infrastructure/Services/WorkbenchBoardCatalog.cs"] = "{0}-boards blob",
            ["src/Workbench/Infrastructure/Services/WorkbenchPageCatalog.cs"] = "pages blob",
            ["src/Workbench/Resources/WorkbenchStrings.resx"] = "strings blob"
        };
        var blobs = new Dictionary<string, string>
        {
            ["c1-boards"] = BoardCatalog(payments: false),
            ["c2-boards"] = BoardCatalog(payments: true),
            ["pages"] = PageCatalog,
            ["strings"] = Resx(english)
        };
        string[] constants =
        [
            "src/Workbench/Components/Pages/Boards/DocsStart/DocsStartBoard.razor.cs:    public const string Id = \"docs-start\";",
            "src/Workbench/Components/Pages/AppPages/Audit/ActivityLogHost.razor.cs:    public const string PageKey = \"activity-log\";",
            "src/Workbench/Components/Pages/Boards/Payments/PaymentsBoard.razor.cs:    public const string Id = \"payments\";",
            "src/Workbench/Components/Pages/Boards/Payments/PaymentsFacts.cs:    public const string Title = \"Payment providers\";",
            "src/Workbench/Components/Pages/Boards/Payments/PaymentsFacts.cs:    public const string Summary = \"Stripe, PayPal and a bank transfer, weighed side by side.\";"
        ];
        ProcessResult Failed(string command, Func<ProcessResult> answer) => failing == command ? new ProcessResult { ExitCode = 128, Output = "fatal: unable to read" } : answer();

        host.Runner.On("git", "for-each-ref", _ => new ProcessResult { ExitCode = 0, Output = $"{commit}\trefs/heads/main\t1765900000\t{shop}\n" });
        host.Runner.On("git", "cat-file --batch-check", spec => Failed("cat-file --batch-check", () => new ProcessResult
        {
            ExitCode = 0,
            Output = string.Concat(spec.StandardInput!.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(name =>
                objects.TryGetValue(name[(name.IndexOf(':', StringComparison.Ordinal) + 1)..], out var found) ? string.Format(CultureInfo.InvariantCulture, found, name[..name.IndexOf(':', StringComparison.Ordinal)]) + "\n" : $"{name} missing\n"))
        }));
        host.Runner.On("git", "cat-file blob", spec => Failed("cat-file blob", () =>
        {
            foreach (var line in blobs[spec.Arguments[2]].Split('\n'))
            {
                spec.OnOutputLine!(line);
            }

            return new ProcessResult { ExitCode = 0 };
        }));
        host.Runner.On("git", "grep", spec => Failed("grep", () => new ProcessResult { ExitCode = 0, Output = string.Concat(constants.Select(c => $"{spec.Arguments[5]}:{c}\n")) }));

        var reader = new WorkbenchBranches(host.Services, new ExtensionProject(host.Services, shop));
        CollectionAssert.AreEqual(new[] { "deploy", "docs-start" }, (await reader.ReadAsync(TestContext.CancellationToken)).Single().Boards.Select(b => b.Id).ToArray());

        commit = "c2";

        foreach (var command in new[] { "cat-file --batch-check", "cat-file blob", "grep" })
        {
            failing = command;
            Assert.AreEqual("c1", (await reader.ReadAsync(TestContext.CancellationToken)).Single().Commit, $"When git {command} fails, the branches stay as git last gave them.");
        }

        failing = null;
        var branch = (await reader.ReadAsync(TestContext.CancellationToken)).Single();

        Assert.AreEqual("c2", branch.Commit, "The read that failed is tried again on the next look.");
        CollectionAssert.AreEqual(new[] { "deploy", "payments", "docs-start" }, branch.Boards.Select(b => b.Id).ToArray(), "Not kept as a catalog with nothing in it.");
    }

    [TestMethod]
    public async Task AFetchInAnyWorktree_Should_Count_SoNoWindowFetchesAgainSoon()
    {
        using var host = new TestHost();
        var shop = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        var gitDir = Directory.CreateDirectory(Path.Combine(shop, ".git")).FullName;

        // git writes FETCH_HEAD in the git folder of the worktree it fetches in, not in the one its worktrees share.
        var fetchHead = Path.Combine(Directory.CreateDirectory(Path.Combine(gitDir, "worktrees", "reminders")).FullName, "FETCH_HEAD");
        File.WriteAllText(fetchHead, "");

        async Task<bool> FetchesAsync()
        {
            host.Runner.Calls.Clear();
            var reader = new WorkbenchBranches(host.Services, new ExtensionProject(host.Services, shop));
            await reader.ReadAsync(TestContext.CancellationToken);
            await reader.Fetching;
            return host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "fetch");
        }

        Assert.IsFalse(await FetchesAsync(), "A fetch in the reminders worktree a moment ago counts in the main clone's window too.");

        File.SetLastWriteTimeUtc(fetchHead, DateTime.UtcNow - WorkbenchBranches.FetchEvery - TimeSpan.FromMinutes(1));
        Assert.IsTrue(await FetchesAsync(), "Once it is older than the wait, the window fetches.");
    }

    [TestMethod]
    public async Task TheFetch_Should_NeverAsk_EvenWhereTheDesktopNamesAnAskpassProgram()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var shop = Path.Combine(host.WorkingDirectory, "shop");
        var asked = Path.Combine(host.Root, "asked");
        var askpass = Path.Combine(host.Root, "askpass.sh");
        File.WriteAllText(askpass, $"#!/bin/sh\necho asked >> '{asked.Replace('\\', '/')}'\necho someone\n");

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            File.SetUnixFileMode(askpass, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // An origin that asks who the user is, as a private repository over HTTPS does.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        using var server = new HttpListener();
        server.Prefixes.Add($"http://localhost:{port}/");
        server.Start();
        var requests = 0;
        var serving = Task.Run(async () =>
        {
            while (true)
            {
                HttpListenerContext context;

                try
                {
                    context = await server.GetContextAsync();
                }
                catch (Exception exp) when (exp is HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }

                Interlocked.Increment(ref requests);
                context.Response.StatusCode = 401;
                context.Response.AddHeader("WWW-Authenticate", "Basic realm=\"origin\"");
                context.Response.Close();
            }
        }, TestContext.CancellationToken);

        await GitAsync(host, host.WorkingDirectory, "init", "-b", "main", shop);
        await GitAsync(host, shop, "remote", "add", "origin", $"http://localhost:{port}/shop.git");

        var desktops = Environment.GetEnvironmentVariable("SSH_ASKPASS");
        Environment.SetEnvironmentVariable("SSH_ASKPASS", askpass.Replace('\\', '/'));

        try
        {
            var reader = new WorkbenchBranches(host.Services, new ExtensionProject(host.Services, shop));
            await reader.ReadAsync(TestContext.CancellationToken);
            await reader.Fetching;
        }
        finally
        {
            Environment.SetEnvironmentVariable("SSH_ASKPASS", desktops);
            server.Stop();
            await serving;
        }

        Assert.IsGreaterThan(0, requests, "The fetch reached origin, which asked who the user is.");
        Assert.IsFalse(File.Exists(asked), "The fetch fails, and is tried again later, rather than open a window that asks.");
    }

    private static readonly (string Name, string Value)[] english =
    [
        ("DeployBoardTitle", "Deploy"),
        ("DeployBoardSummary", "How the project ships."),
        ("DeployBoardVersion1", "The first version."),
        ("DocsStartBoardTitle", "Start here"),
        ("BoardKindHowItWorks", "How it works"),
        ("BoardKindComparison", "Comparisons"),
        ("BoardKindGuide", "Guides"),
        ("ThemePageTitle", "Theme"),
        ("ThemePageDescription", "The design system."),
        ("CategoryDesignSystem", "Design system"),
        ("ActivityLogTitle", "Activity log"),
        ("ActivityLogDescription", "Who did what."),
        ("CategoryAppPages", "App pages")
    ];

    private static void WriteWorkbench(string root, bool payments)
    {
        Write(root, "src/Workbench/Infrastructure/Services/WorkbenchBoardCatalog.cs", BoardCatalog(payments));
        Write(root, "src/Workbench/Infrastructure/Services/WorkbenchPageCatalog.cs", PageCatalog);
        Write(root, "src/Workbench/Resources/WorkbenchStrings.resx", Resx(english));
        Write(root, "src/Workbench/Resources/WorkbenchStrings.fa.resx", Resx([("DeployBoardTitle", "انتشار")]));
        Write(root, "src/Workbench/Components/Pages/Boards/DocsStart/DocsStartBoard.razor.cs", "namespace Shop.Workbench;\n\npublic partial class DocsStartBoard\n{\n    public const string Id = \"docs-start\";\n}\n");
        Write(root, "src/Workbench/Components/Pages/AppPages/Audit/ActivityLogHost.razor.cs", "namespace Shop.Workbench;\n\npublic partial class ActivityLogHost\n{\n    public const string PageKey = \"activity-log\";\n}\n");

        if (payments)
        {
            Write(root, "src/Workbench/Components/Pages/Boards/Payments/PaymentsBoard.razor.cs", "namespace Shop.Workbench;\n\npublic partial class PaymentsBoard\n{\n    public const string Id = \"payments\";\n}\n");
            Write(root, "src/Workbench/Components/Pages/Boards/Payments/PaymentsFacts.cs", "namespace Shop.Workbench;\n\npublic static class PaymentsFacts\n{\n    public const string Title = \"Payment providers\";\n\n    public const string Summary = \"Stripe, PayPal and a bank transfer, weighed side by side.\";\n}\n");
        }
    }

    /// <summary>A board catalog as the template writes one, with what could trip a reader: a call of Build before it, quotes and brackets in comments and strings.</summary>
    private static string BoardCatalog(bool payments) => BoardCatalogSource
        .Replace("// VERSION 2", payments ? """new(2, "2026-12-16T09:00:00+01:00", "Adds the payments.")""" : "", StringComparison.Ordinal)
        .Replace("// PAYMENTS", payments ? PaymentsBoard : "", StringComparison.Ordinal);

    private const string PaymentsBoard = """
        new(PaymentsBoard.Id, PaymentsFacts.Title, PaymentsFacts.Summary, BitIconName.Money, typeof(PaymentsBoard), new(2026, 12, 16), Kind: WorkbenchBoardKind.Comparison)
                {
                    Versions = [new(1, "2026-12-16T10:00:00+01:00", "Stripe and PayPal, side by side.")]
                },
        """;

    private const string BoardCatalogSource = """
        [assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Shop.Workbench.Infrastructure.Services.WorkbenchBoardCatalog))]

        namespace Shop.Workbench.Infrastructure.Services;

        /// <summary>The boards. A "quoted" word, an apostrophe's (and a bracket [.</summary>
        public static class WorkbenchBoardCatalog
        {
            private static List<WorkbenchBoard>? built;

            private static List<WorkbenchBoard> Built => built ??= [.. Build()];

            // The guides go last, in reading order (don't reorder them).
            private static IEnumerable<WorkbenchBoard> Build() =>
            [
                new("deploy", nameof(WorkbenchStrings.DeployBoardTitle), nameof(WorkbenchStrings.DeployBoardSummary), BitIconName.Rocket, typeof(DeployBoard), new(2026, 11, 25), "primary", WorkbenchBoardKind.HowItWorks)
                {
                    Versions =
                    [
                        new(1, "2026-11-26T01:49:26+01:00", nameof(WorkbenchStrings.DeployBoardVersion1)),
                        // VERSION 2
                    ]
                },
                new(DocsStartBoard.Id, nameof(WorkbenchStrings.DocsStartBoardTitle), "Who the guides are for, (and why)", BitIconName.ReadingMode, typeof(DocsStartBoard), new(2026, 12, 5), "primary", WorkbenchBoardKind.Guide)
                {
                    Versions = [new(1, "2026-12-05T23:50:00+01:00", "The first version.")]
                },
                // PAYMENTS
            ];
        }
        """;

    /// <summary>A page catalog as the template writes one: switches inside a page's initializer, and an entry in a preprocessor block.</summary>
    private const string PageCatalog = """
        using Shop.Workbench.Components.Pages.AppPages.Audit;

        namespace Shop.Workbench.Infrastructure.Services;

        public static class WorkbenchPageCatalog
        {
            private static IReadOnlyList<WorkbenchPageInfo>? pages;

            public static IReadOnlyList<WorkbenchPageInfo> Pages => pages ??= Build();

            private static IReadOnlyList<WorkbenchPageInfo> Build() =>
            [
                new("theme",
                    nameof(WorkbenchStrings.ThemePageTitle),
                    nameof(WorkbenchStrings.ThemePageDescription),
                    BitIconName.Color,
                    typeof(ThemePage),
                    nameof(WorkbenchStrings.CategoryDesignSystem),
                    ["BitButton", "BitTextField"],
                    nameof(WorkbenchStrings.ThemePageCaption))
                {
                    Switches =
                    [
                        new("section", nameof(WorkbenchStrings.ThemeSwitchSection),
                        [
                            new("colors", nameof(WorkbenchStrings.ThemeColors)),
                        ]),
                    ]
                },
        #if (signalR == true)
                new(ActivityLogHost.PageKey,
                    nameof(WorkbenchStrings.ActivityLogTitle),
                    nameof(WorkbenchStrings.ActivityLogDescription),
                    BitIconName.FullHistory,
                    // The app's own page, on sample rows (See ActivityLogHost).
                    typeof(ActivityLogHost),
                    nameof(WorkbenchStrings.CategoryAppPages),
                    [])
        #endif
            ];
        }
        """;

    private static string Resx(IEnumerable<(string Name, string Value)> texts)
        => "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root>\n"
           + string.Concat(texts.Select(t => $"  <data name=\"{t.Name}\" xml:space=\"preserve\">\n    <value>{t.Value}</value>\n  </data>\n"))
           + "</root>\n";

    private static void Write(string root, string path, string content)
    {
        var file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    private static async Task GitAsync(TestHost host, string folder, params string[] arguments)
    {
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
    }
}
