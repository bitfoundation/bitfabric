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
/// <param name="Workbench">The sample project's Workbench: <see cref="VsCodeStandIn.WorkbenchRunning"/>, <see cref="VsCodeStandIn.WorkbenchStopped"/> or <see cref="VsCodeStandIn.WorkbenchNone"/>.</param>
/// <param name="FrameAncestor">The Workbench's origin, which frames the pages besides VS Code.</param>
public sealed record VsCodeView(string Language, bool IsDark, string Ais, string Workbench, string FrameAncestor);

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
    public const string WorkbenchStopped = "stopped";
    public const string WorkbenchNone = "none";

    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim building = new(1, 1);
    private static readonly ConcurrentDictionary<VsCodeView, Task<ServedPages>> served = new();
    private static readonly Lazy<Task<SampleWorkbench>> sampleWorkbench = new(SampleWorkbench.StartAsync);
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
            Directory.Delete(folder, recursive: true);
        }

        var home = Directory.CreateDirectory(Path.Combine(folder, "home")).FullName;
        var project = Directory.CreateDirectory(Path.Combine(folder, "shop")).FullName;
        Directory.CreateDirectory(Path.Combine(project, ".git"));
        await File.WriteAllTextAsync(Path.Combine(project, ".git", "HEAD"), "ref: refs/heads/main\n");
        await File.WriteAllTextAsync(Path.Combine(project, "bit.json"), """{ "template": "bit-bp", "name": "Shop" }""");

        var workbenches = Directory.CreateDirectory(Path.Combine(home, ".bitplatform", "workbenches")).FullName;
        var gitCommonDir = Path.Combine(project, ".git").Replace('\\', '/');
        var worktree = Directory.CreateDirectory(Path.Combine(folder, "shop.Worktrees", "reminders")).FullName;
        await File.WriteAllTextAsync(Path.Combine(worktree, ".git"), $"gitdir: {gitCommonDir}/worktrees/reminders\n");

        if (view.Workbench is WorkbenchRunning)
        {
            var workbench = await sampleWorkbench.Value;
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

        if (view.Workbench is WorkbenchRunning or WorkbenchStopped)
        {
            var known = Directory.CreateDirectory(Path.Combine(workbenches, "known")).FullName;
            await File.WriteAllTextAsync(Path.Combine(known, $"{KnownName(worktree)}.json"),
                JsonSerializer.Serialize(new { workingTree = worktree.Replace('\\', '/'), gitCommonDir, boards = SampleWorkbench.WorktreeBoards, pages = SampleWorkbench.WorktreePages }, json));

            if (view.Workbench is WorkbenchStopped)
            {
                await File.WriteAllTextAsync(Path.Combine(known, $"{KnownName(project)}.json"),
                    JsonSerializer.Serialize(new { workingTree = project.Replace('\\', '/'), gitCommonDir, boards = SampleWorkbench.Boards, pages = SampleWorkbench.Pages }, json));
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

        public static object[] Boards { get; } =
        [
            new { id = "payment-providers", title = "Payment providers", summary = "Stripe, Mollie and Adyen side by side for your shop", kind = "comparison", version = new { number = 2 } },
            new { id = "next-release", title = "What the next release brings", summary = "Bookings, reminders and a faster checkout", kind = "report" },
            .. Enumerable.Range(1, 26).Select(i => new { id = $"guide-{i}", title = $"Guide {i}", kind = "guide" })
        ];

        /// <summary>What a worktree's Workbench had when it last ran, before it stopped.</summary>
        public static object[] WorktreeBoards { get; } =
        [
            new { id = "reminder-channels", title = "Reminders: email, SMS or push", summary = "What each costs and who reads it", kind = "comparison" }
        ];

        public static object[] WorktreePages { get; } =
        [
            new { key = "reminders", title = "Reminder settings", group = "Shop", status = "draft" }
        ];

        public static object[] Pages { get; } =
        [
            new { key = "bookings", title = "Bookings", group = "Shop", status = "inreview" },
            new { key = "orders", title = "Orders", group = "Shop", status = "approved" }
        ];

        public static async Task<SampleWorkbench> StartAsync()
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath(), EnvironmentName = Environments.Production });
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

            var app = builder.Build();
            app.MapGet("/api/workbench", () => Results.Json(new { }));
            app.MapGet("/api/boards", () => Results.Json(Boards));
            app.MapGet("/api/pages", () => Results.Json(Pages));
            app.MapGet("/api/progress", () => Results.Json(new object[]
            {
                new { id = "bookings", title = "Add a bookings page", status = "working", page = "/progress/bookings", needsYou = 1, steps = new { done = 2, total = 7 }, updatedAt = DateTimeOffset.UtcNow }
            }));

            await app.StartAsync();

            return new() { Port = new Uri(app.Urls.First()).Port };
        }
    }
}
