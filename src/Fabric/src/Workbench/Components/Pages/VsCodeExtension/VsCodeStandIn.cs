using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <param name="Language">VS Code's display language, which the pages show in when bit has it.</param>
/// <param name="IsDark">VS Code's Dark Modern theme rather than its Light Modern.</param>
/// <param name="Ais">Which AI extensions VS Code has: <see cref="VsCodeStandIn.AisInstalled"/> or <see cref="VsCodeStandIn.AisNone"/>.</param>
/// <param name="Workbench">The sample project's Workbench: <see cref="VsCodeStandIn.WorkbenchRunning"/>, <see cref="VsCodeStandIn.WorkbenchBusy"/>, <see cref="VsCodeStandIn.WorkbenchStopped"/> or <see cref="VsCodeStandIn.WorkbenchNone"/>.</param>
/// <param name="License">The sample project's license: <see cref="VsCodeStandIn.LicenseSilent"/> or <see cref="VsCodeStandIn.LicenseMissing"/>.</param>
/// <param name="FrameAncestor">The Workbench's origin, which frames the pages besides VS Code.</param>
public sealed record VsCodeView(string Language, bool IsDark, string Ais, string Workbench, string License, string FrameAncestor);

/// <summary>
/// Stands in for VS Code, so the Workbench shows bit's VS Code extension as it is rather than a copy (specs/vscode-extension.md
/// in bitfabric-internal): it builds this repository's bit CLI (src/Cli), starts <c>bit extension serve</c> the way the
/// extension does, and answers it the way VS Code would, on a sample project whose Workbench answers from sample boards and
/// pages. One bit runs for each language, theme and switches while the Workbench runs, and a change to bit's code builds it
/// again on the next load. Nothing reaches the user's own bit settings: each bit gets a home folder of its own.
/// </summary>
public static class VsCodeStandIn
{
    public const string AisSwitch = "ais";
    public const string AisInstalled = "installed";
    public const string AisNone = "none";

    public const string WorkbenchSwitch = "workbench";
    public const string WorkbenchRunning = "running";
    public const string WorkbenchBusy = "busy";
    public const string WorkbenchStopped = "stopped";
    public const string WorkbenchNone = "none";

    public const string LicenseSwitch = "license";
    public const string LicenseSilent = "silent";
    public const string LicenseMissing = "missing";

    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim building = new(1, 1);
    private static readonly ConcurrentDictionary<VsCodeView, Task<ServedPages>> served = new();
    private static readonly Lazy<Task<SampleWorkbench>> sampleWorkbench = new(() => SampleWorkbench.StartAsync(SampleData.Few));
    private static readonly Lazy<Task<SampleWorkbench>> busyWorkbench = new(() => SampleWorkbench.StartAsync(SampleData.Busy));
    private static DateTime builtAt;

    /// <summary>The address of the pages for <paramref name="view"/>, which ends with a slash: <c>side</c> or <c>home</c> follows it.</summary>
    public static async Task<string> PagesAsync(VsCodeView view, CancellationToken cancellationToken)
    {
        var cli = FindCli() ?? throw new InvalidOperationException("bit CLI's code (src/Cli/Bit.Cli) isn't next to this Workbench.");

        await building.WaitAsync(cancellationToken);

        try
        {
            if (NewestChange(Path.GetDirectoryName(cli.Project)!) > builtAt)
            {
                // A build can't replace the files a running bit holds.
                await StopAllAsync();
                await BuildAsync(cli, cancellationToken);
                builtAt = DateTime.UtcNow;
            }
        }
        finally
        {
            building.Release();
        }

        for (var attempt = 0; ; attempt++)
        {
            var pages = served.GetOrAdd(view, v => StartAsync(cli, v));
            ServedPages running;

            try
            {
                running = await pages.WaitAsync(cancellationToken);
            }
            catch when (cancellationToken.IsCancellationRequested is false)
            {
                // The next load starts it again.
                served.TryRemove(KeyValuePair.Create(view, pages));
                throw;
            }

            if (running.Process.HasExited is false)
                return running.Url;

            served.TryRemove(KeyValuePair.Create(view, pages));

            if (attempt > 0)
                throw new InvalidOperationException("bit's pages stopped as they started.");
        }
    }

    private sealed record Cli(string Project, string Dll);

    private sealed record ServedPages(Process Process, string Url);

    private static Cli? FindCli()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
            {
                var project = Path.Combine(folder.FullName, "src", "Cli", "Bit.Cli", "Bit.Cli.csproj");

                if (File.Exists(project))
                    return new(project, Path.Combine(folder.FullName, "artifacts", "workbench-bit", "bin", "Bit.Cli", "debug", "bit.dll"));
            }
        }

        return null;
    }

    private static DateTime NewestChange(string folder)
        => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") is false && file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") is false)
            .Select(File.GetLastWriteTimeUtc)
            .DefaultIfEmpty(DateTime.MinValue)
            .Max();

    private static async Task BuildAsync(Cli cli, CancellationToken cancellationToken)
    {
        var artifacts = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(cli.Dll)!, "..", "..", ".."));
        using var build = Process.Start(new ProcessStartInfo("dotnet", ["build", cli.Project, "--artifacts-path", artifacts, "-nologo", "-v", "q"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        })!;

        var output = build.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = build.StandardError.ReadToEndAsync(cancellationToken);
        await build.WaitForExitAsync(cancellationToken).WaitAsync(TimeSpan.FromMinutes(5), cancellationToken);

        if (build.ExitCode != 0)
            throw new InvalidOperationException($"bit CLI didn't build:{Environment.NewLine}{await output}{await errors}");
    }

    private static async Task GitAsync(string folder, params string[] arguments)
    {
        using var git = Process.Start(new ProcessStartInfo("git", ["-C", folder, .. arguments]) { UseShellExecute = false })!;
        await git.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));

        if (git.ExitCode != 0)
            throw new InvalidOperationException($"git {arguments[0]} failed in the sample project.");
    }

    private static async Task StopAllAsync()
    {
        foreach (var (view, pages) in served.ToArray())
        {
            served.TryRemove(view, out _);

            try
            {
                var running = await pages;
                running.Process.StandardInput.Close();

                if (running.Process.WaitForExit(TimeSpan.FromSeconds(5)) is false)
                {
                    running.Process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception exp) when (exp is InvalidOperationException or IOException or JsonException or TimeoutException)
            {
            }
        }
    }

    private static async Task<ServedPages> StartAsync(Cli cli, VsCodeView view)
    {
        var folder = Path.Combine(Path.GetTempPath(), "bit-workbench-vscode", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(view.ToString())))[..12]);

        if (Directory.Exists(folder))
        {
            // git writes its objects read-only, which Windows doesn't delete.
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(folder, recursive: true);
        }

        var home = Directory.CreateDirectory(Path.Combine(folder, "home")).FullName;
        var project = Directory.CreateDirectory(Path.Combine(folder, "shop")).FullName;
        Directory.CreateDirectory(Path.Combine(project, ".git"));
        await File.WriteAllTextAsync(Path.Combine(project, ".git", "HEAD"), "ref: refs/heads/main\n");
        await File.WriteAllTextAsync(Path.Combine(project, "bit.json"), view.License is LicenseMissing
            ? """{ "template": "bit-bp", "name": "Shop", "projectId": "7c1f0b52-3d6e-4a8f-9b21-5e4d8c7a6f10" }"""
            : """{ "template": "bit-bp", "name": "Shop" }""");

        if (view.License is LicenseMissing)
        {
            // The link to a license names the project's first commit.
            await GitAsync(project, "init", "--quiet");
            await GitAsync(project, "-c", "user.name=Shop", "-c", "user.email=shop@example.com", "-c", "commit.gpgsign=false", "commit", "--quiet", "--allow-empty", "-m", "Shop");
        }

        var data = view.Workbench is WorkbenchBusy ? SampleData.Busy : SampleData.Few;
        var workbenches = Directory.CreateDirectory(Path.Combine(home, ".bitplatform", "workbenches")).FullName;
        var gitCommonDir = Path.Combine(project, ".git").Replace('\\', '/');
        var worktree = Directory.CreateDirectory(Path.Combine(folder, "shop.Worktrees", data.Worktree)).FullName;
        await File.WriteAllTextAsync(Path.Combine(worktree, ".git"), $"gitdir: {gitCommonDir}/worktrees/{data.Worktree}\n");

        if (view.Workbench is WorkbenchRunning or WorkbenchBusy)
        {
            var workbench = await (view.Workbench is WorkbenchBusy ? busyWorkbench : sampleWorkbench).Value;
            await File.WriteAllTextAsync(Path.Combine(workbenches, $"{workbench.Port}.json"), JsonSerializer.Serialize(new
            {
                port = workbench.Port,
                url = workbench.Url,
                processId = Environment.ProcessId,
                startedAt = DateTimeOffset.UtcNow,
                gitCommonDir,
                workingTree = project.Replace('\\', '/')
            }, json));
        }

        if (view.Workbench is not WorkbenchNone)
        {
            var known = Directory.CreateDirectory(Path.Combine(workbenches, "known")).FullName;
            await File.WriteAllTextAsync(Path.Combine(known, $"{KnownName(worktree)}.json"),
                JsonSerializer.Serialize(new { workingTree = worktree.Replace('\\', '/'), gitCommonDir, boards = data.WorktreeBoards, pages = data.WorktreePages }, json));

            if (view.Workbench is WorkbenchStopped)
            {
                await File.WriteAllTextAsync(Path.Combine(known, $"{KnownName(project)}.json"),
                    JsonSerializer.Serialize(new { workingTree = project.Replace('\\', '/'), gitCommonDir, boards = data.Boards, pages = data.Pages }, json));
            }
        }

        var start = new ProcessStartInfo("dotnet", [cli.Dll, "extension", "serve", "--project", project, "--language", view.Language,
            "--host-pid", Environment.ProcessId.ToString(CultureInfo.InvariantCulture), "--frame-ancestor", view.FrameAncestor])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false)
        };
        start.Environment["BIT_CLI_HOME"] = home;
        start.Environment["DO_NOT_TRACK"] = "1";

        var process = Process.Start(start)!;
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();

        var first = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(1))
                    ?? throw new InvalidOperationException("bit ended before it served the pages.");
        var url = JsonNode.Parse(first)?["url"]?.GetValue<string>() ?? throw new InvalidOperationException($"bit said {first}");

        var state = new JsonObject
        {
            ["bit"] = "state",
            ["isKnown"] = true,
            ["appName"] = "Visual Studio Code",
            ["uriScheme"] = "vscode",
            ["language"] = view.Language,
            ["telemetryLevel"] = "off",
            ["platform"] = "win32",
            ["chatDisabled"] = false,
            ["chatDisabledSet"] = true,
            ["zoomLevel"] = 0,
            ["colorTheme"] = view.IsDark ? "Default Dark Modern" : "Default Light Modern",
            ["extensions"] = new JsonArray([.. (view.Ais is AisInstalled ? new[] { "anthropic.claude-code", "openai.chatgpt" } : []).Select(id => (JsonNode)id!)])
        };

        var writer = process.StandardInput;
        var sending = new SemaphoreSlim(1, 1);

        async Task SendAsync(JsonNode message)
        {
            await sending.WaitAsync();

            try
            {
                await writer.WriteLineAsync(message.ToJsonString());
                await writer.FlushAsync();
            }
            finally
            {
                sending.Release();
            }
        }

        await SendAsync(new JsonObject { ["bit"] = "theme", ["kind"] = view.IsDark ? "vscode-dark" : "vscode-light", ["vars"] = VsCodeTheme.Vars(view.IsDark) });
        await SendAsync(state.DeepClone());

        _ = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                JsonNode? message;

                try
                {
                    message = JsonNode.Parse(line);
                }
                catch (JsonException)
                {
                    continue;
                }

                if (message?["bit"]?.GetValue<string>() is not "request")
                    continue;

                var parameters = message["params"];
                JsonObject result = message["method"]?.GetValue<string>() switch
                {
                    "openChat" => new() { ["opened"] = true },
                    "install" => Installed(parameters?["id"]?.GetValue<string>()),
                    "showExtension" => new() { ["shown"] = true },
                    "copy" => new() { ["copied"] = true },
                    "openExternal" => new() { ["opened"] = true },
                    "openTab" => new() { ["opened"] = true },
                    "firstTime" => new() { ["first"] = false },
                    "command" => new() { ["ran"] = true },
                    "setting" => Set(parameters?["section"]?.GetValue<string>(), parameters?["value"]),
                    _ => new() { ["error"] = "Not in the Workbench's stand-in of VS Code" }
                };

                await SendAsync(new JsonObject { ["bit"] = "response", ["id"] = message["id"]?.DeepClone(), ["result"] = result });

                if (result.ContainsKey("installed") || result.ContainsKey("changed"))
                {
                    await SendAsync(state.DeepClone());
                }
            }
        });

        JsonObject Installed(string? id)
        {
            if (id is not null)
            {
                state["extensions"]!.AsArray().Add(id);
            }

            return new() { ["installed"] = true };
        }

        JsonObject Set(string? section, JsonNode? value)
        {
            if (section is "chat.disableAIFeatures" && value is not null)
            {
                state["chatDisabled"] = value.GetValue<bool>();
            }

            return new() { ["changed"] = true };
        }

        return new(process, url);
    }

    /// <summary>The name bit gives the file that keeps what a folder's Workbench had, in bit CLI's WorkbenchFinder.</summary>
    private static string KnownName(string workingTree)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingTree).Replace('\\', '/'));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsLinux() ? path : path.ToUpperInvariant())))[..16];
    }

    /// <summary>The sample project's Workbench, as the extension finds one: it answers what a Workbench answers bit, from sample data.</summary>
    private sealed class SampleWorkbench
    {
        public required int Port { get; init; }

        public string Url => $"http://127.0.0.1:{Port}";

        public static async Task<SampleWorkbench> StartAsync(SampleData data)
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath(), EnvironmentName = Environments.Production });
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

            var app = builder.Build();
            app.MapGet("/api/workbench", () => Results.Json(new { }));
            app.MapGet("/api/boards", () => Results.Json(data.Boards));
            app.MapGet("/api/pages", () => Results.Json(data.Pages));
            app.MapGet("/api/progress", () => Results.Json(data.Tasks));

            await app.StartAsync();

            return new() { Port = new Uri(app.Urls.First()).Port };
        }
    }

    private sealed record SampleBoard(string Id, string Title, string? Summary, string Kind, string Group, SampleVersion? Version = null);

    private sealed record SampleVersion(int Number);

    private sealed record SamplePage(string Key, string Title, string Group, string Status);

    private sealed record SampleTask(string Id, string Title, string Status, string Page, int NeedsYou, SampleSteps Steps, DateTimeOffset UpdatedAt);

    private sealed record SampleSteps(int Done, int Total);

    /// <summary>
    /// What the sample project's Workbench answers, in the groups a Workbench gives them, and what a worktree's Workbench had
    /// when it last ran: a few of each, or as many as a project gathers over months.
    /// </summary>
    private sealed record SampleData(string Worktree, SampleBoard[] Boards, SamplePage[] Pages, SampleTask[] Tasks, SampleBoard[] WorktreeBoards, SamplePage[] WorktreePages)
    {
        private const string HowItWorks = "How it works";
        private const string Comparisons = "Comparisons";
        private const string Plans = "Plans";
        private const string Reports = "Reports";
        private const string Docs = "Docs for developers and AI agents";

        private const string DesignSystem = "Design system";
        private const string Dashboards = "Dashboards";
        private const string DataAndMaps = "Data and maps";
        private const string Ai = "AI";
        private const string Planning = "Planning";
        private const string AppPages = "Your app's pages";
        private const string LandingPages = "Landing pages";

        /// <summary>The guides bit Boilerplate ships, in the order a project's Workbench lists them.</summary>
        private static readonly SampleBoard[] guides = [.. new[]
        {
            "Start here", "Entity Framework Core", "DTOs and Mapperly", "API controllers and OData", "Cancellation and background jobs",
            "Localization", "Exceptions and error handling", "ASP.NET Core Identity", "Blazor pages, components, styling and navigation",
            "Dependency injection", "Configuration (appsettings.json)", "TypeScript, the build and JavaScript interop",
            "Blazor modes, pre-rendering and PWA", "Force update", "Response caching", "Logging, OpenTelemetry and health checks",
            "CI/CD pipeline and environments", "Automated testing (Unitigration tests)", "Available Agent Skills", "The project's root files",
            ".NET Aspire", ".NET MAUI and Blazor Hybrid", "In-app dev tools (bit BevTools)", "WebAuthn and passwordless sign-in", "Landing page"
        }.Select((title, i) => new SampleBoard($"guide-{i + 1}", title, null, "guide", Docs))];

        public static SampleData Few { get; } = new(
            "reminders",
            [
                new("payment-providers", "Payment providers", "Stripe, Mollie and Adyen side by side for your shop", "comparison", Comparisons, new(2)),
                new("next-release", "What the next release brings", "Bookings, reminders and a faster checkout", "report", Reports),
                .. guides
            ],
            [
                new("bookings", "Bookings", AppPages, "inreview"),
                new("orders", "Orders", AppPages, "approved")
            ],
            [new("bookings", "Add a bookings page", "working", "/progress/bookings", 1, new(2, 7), DateTimeOffset.UtcNow)],
            [new("reminder-channels", "Reminders: email, SMS or push", "What each costs and who reads it", "comparison", Comparisons), .. guides],
            [new("reminders", "Reminder settings", AppPages, "draft")]);

        public static SampleData Busy { get; } = new(
            "spring-sale",
            [
                new("checkout-flow", "How checkout works", "From the cart to the receipt, step by step", "howitworks", HowItWorks),
                new("bookings-calendar", "How bookings reach your calendar", "From the booking page to your phone's calendar", "howitworks", HowItWorks),
                new("where-data-lives", "Where your data lives", "Your server, your backups and what leaves them", "howitworks", HowItWorks),
                new("sign-in-safety", "How sign-in keeps accounts safe", "Passwords, passkeys and two-step sign-in", "howitworks", HowItWorks),
                new("emails", "How emails leave your app", "From your app to your customer's inbox", "howitworks", HowItWorks),
                new("payment-providers", "Payment providers", "Stripe, Mollie and Adyen side by side for your shop", "comparison", Comparisons, new(3)),
                new("reminder-channels", "Reminders: email, SMS or push", "What each costs and who reads it", "comparison", Comparisons, new(2)),
                new("hosting", "Hosting: your server or the cloud", "What each costs a month, and who keeps it running", "comparison", Comparisons),
                new("search", "Search: built in or Algolia", "Speed, price and typo tolerance", "comparison", Comparisons),
                new("maps", "Maps for your store locations", "Google Maps, Mapbox and OpenStreetMap", "comparison", Comparisons),
                new("images", "Where product photos are kept", "Your server, Azure or Cloudflare", "comparison", Comparisons),
                new("spring-sale-plan", "Spring sale plan", "What changes, and when", "plan", Plans, new(4)),
                new("old-shop-data", "Moving the old shop's data", "Customers, orders and products, table by table", "plan", Plans),
                new("loyalty", "Loyalty points, step by step", "Earning, spending and expiring points", "plan", Plans),
                new("germany", "Going live in Germany", "Language, VAT, invoices and the imprint", "plan", Plans),
                new("mobile-launch", "Launching the phone apps", "App Store and Google Play, week by week", "plan", Plans),
                new("next-release", "What the next release brings", "Bookings, reminders and a faster checkout", "report", Reports, new(2)),
                new("last-week-errors", "Last week's errors", "What failed, for whom, and what fixed it", "report", Reports),
                new("page-speed", "Page speed, before and after", "Every page, on a phone and a laptop", "report", Reports),
                new("checkout-tests", "Checkout's test results", "Every way to pay, on every device", "report", Reports),
                .. guides
            ],
            [
                .. PagesIn(DesignSystem, ("Theme", "built"), ("Buttons and forms", "built"), ("Icons", "approved")),
                .. PagesIn(Dashboards, ("Sales overview", "built"), ("Today's orders", "built"), ("Inventory alerts", "approved"), ("Customer insights", "inreview"), ("Marketing results", "draft"), ("Staff performance", "draft")),
                .. PagesIn(DataAndMaps, ("Store map", "built"), ("Delivery zones", "approved"), ("Sales by region", "inreview"), ("Product import", "built"), ("Price list", "draft")),
                .. PagesIn(Ai, ("Shopping assistant", "inreview"), ("Product descriptions", "approved"), ("Support chat", "built")),
                .. PagesIn(Planning, ("Release roadmap", "approved"), ("Spring sale timeline", "inreview"), ("Launch checklist", "draft")),
                .. PagesIn(AppPages, ("Home", "built"), ("Products", "built"), ("Product details", "built"), ("Cart", "built"), ("Checkout", "built"),
                         ("Order confirmation", "built"), ("Orders", "approved"), ("Order details", "approved"), ("Bookings", "inreview"), ("Booking calendar", "inreview"),
                         ("Customers", "built"), ("Customer profile", "built"), ("Sign in", "built"), ("Sign up", "built"), ("Forgot password", "built"),
                         ("Settings", "built"), ("Notifications", "approved"), ("Reviews", "inreview"), ("Wishlist", "draft"), ("Coupons", "draft"),
                         ("Shipping rates", "approved"), ("Returns", "inreview"), ("Invoices", "built"), ("Inventory", "built")),
                .. PagesIn(LandingPages, ("Shop home page", "built"), ("Spring sale", "inreview"), ("About us", "built"), ("Pricing", "approved"), ("Contact", "built"), ("Store locations", "draft"))
            ],
            [
                new("bookings", "Add a bookings page", "working", "/progress/bookings", 1, new(2, 7), DateTimeOffset.UtcNow),
                new("spring-sale", "Spring sale landing page", "working", "/progress/spring-sale", 2, new(1, 4), DateTimeOffset.UtcNow.AddMinutes(-5)),
                new("old-shop-data", "Move the old shop's data", "working", "/progress/old-shop-data", 0, new(5, 9), DateTimeOffset.UtcNow.AddMinutes(-2)),
                new("checkout-phones", "Fix checkout on phones", "working", "/progress/checkout-phones", 0, new(6, 8), DateTimeOffset.UtcNow.AddMinutes(-20)),
                new("deploy", "Put the shop online", "done", "/progress/deploy", 0, new(9, 9), DateTimeOffset.UtcNow.AddHours(-3))
            ],
            [
                new("sale-banners", "Spring sale banners", "Three looks for the home page", "comparison", Comparisons),
                new("discount-rules", "How sale prices are worked out", "Coupons, sale prices and which wins", "howitworks", HowItWorks),
                .. guides
            ],
            [new("sale-countdown", "Sale countdown", LandingPages, "draft"), new("coupon-editor", "Coupon editor", AppPages, "draft")]);

        private static IEnumerable<SamplePage> PagesIn(string group, params (string Title, string Status)[] pages)
            => pages.Select(page => new SamplePage(page.Title.ToLowerInvariant().Replace(' ', '-').Replace("'", "", StringComparison.Ordinal), page.Title, group, page.Status));
    }
}
