using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Bit.BlazorUI;
using Bit.Cli.Extension.Components;
using Bit.Cli.Infrastructure;
using Microsoft.AspNetCore.DataProtection;

namespace Bit.Cli.Extension;

/// <summary>
/// <c>bit extension serve</c>: the pages of bit's VS Code extension, as Blazor Server on this computer only, for one VS Code
/// window. The extension frames them in its webviews and talks to them over standard input and output (See <see cref="VsCodeHost"/>).
/// </summary>
public static class ExtensionServer
{
    /// <summary>Who may frame the pages: VS Code's webviews, on the desktop and in a browser.</summary>
    public const string FrameAncestors = "'self' vscode-webview: vscode-file: https://*.vscode-cdn.net";

    /// <summary>An origin on this computer, such as the Workbench's, which shows the pages to design them (<c>--frame-ancestor</c>).</summary>
    public static bool IsLocalOrigin(string origin)
        => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.IsLoopback
           && uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && origin.EndsWith('/') is false;

    public static async Task<int> RunAsync(CliServices cli, string folder, int? hostProcessId, TextReader input, TextWriter output, CancellationToken cancellationToken, string? frameAncestor = null)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var pathBase = $"/t/{token}";
        var host = new VsCodeHost(output);
        var project = new ExtensionProject(cli, folder);

        var hidingCopilot = 0;

        host.Changed += () =>
        {
            if (host.State.IsKnown)
            {
                cli.Settings.FollowVsCodeTelemetry(host.State.TelemetryLevel is not "all");
            }

            if (host.State.TelemetryLevel is not "all")
            {
                cli.Telemetry.SendErrorsOnly();
            }

            if (host.State.IsKnown && Interlocked.Exchange(ref hidingCopilot, 1) == 0)
            {
                _ = HideCopilotOnceAsync(cli, host);
            }
        };

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ExtensionServer).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            EnvironmentName = Environments.Production
        });

        // Run from a build rather than an install, the static assets are where the build left them.
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, $"{builder.Environment.ApplicationName}.staticwebassets.runtime.json")))
        {
            builder.WebHost.UseStaticWebAssets();
        }

        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new CliLogProvider(cli.Log));
        builder.Configuration["AllowedHosts"] = "127.0.0.1;localhost";
        builder.WebHost.UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddBitBlazorUIServices();
        builder.Services.AddBitBlazorUIExtrasServices();
        builder.Services.AddLocalization();
        builder.Services.AddAntiforgery(antiforgery => antiforgery.SuppressXFrameOptionsHeader = true);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddSingleton(cli);
        builder.Services.AddSingleton(host);
        builder.Services.AddSingleton(project);
        builder.Services.AddSingleton(new HttpClient());
        builder.Services.AddSingleton<WorkbenchFinder>();
        builder.Services.AddSingleton<WorkbenchBranches>();
        builder.Services.AddSingleton<ExtensionLicense>();
        builder.Services.AddSingleton<ExtensionAnnouncement>();
        builder.Services.AddScoped<ExtensionActions>();

        await using var app = builder.Build();

        // Every address starts with the run's token, so only the extension, which got it on its first line, can use the pages.
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(pathBase) is false)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
        });

        app.UsePathBase(pathBase);
        app.UseRouting();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<ExtensionApp>()
            .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = frameAncestor is null ? FrameAncestors : $"{FrameAncestors} {frameAncestor}");

        await app.StartAsync(cancellationToken);

        var address = app.Urls.First().Replace("[::1]", "127.0.0.1", StringComparison.Ordinal);
        host.SendReady($"{address.TrimEnd('/')}{pathBase}/");

        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, app.Lifetime.ApplicationStopping);
        var reading = host.ReadAsync(input, stopping.Token);
        var watching = WatchHostAsync(hostProcessId, stopping.Token);

        await Task.WhenAny(reading, watching, Task.Delay(Timeout.Infinite, stopping.Token).ContinueWith(_ => { }, TaskScheduler.Default));
        await app.StopAsync(CancellationToken.None);

        return CliApp.ExitOk;
    }

    /// <summary>The first time bit's extension runs in a VS Code, which the extension keeps for it, as VS Code has its own Copilot.</summary>
    private static async Task HideCopilotOnceAsync(CliServices cli, VsCodeHost host)
    {
        var first = await host.RequestAsync("firstTime", new { key = "copilotHidden" });

        if (first is { ValueKind: System.Text.Json.JsonValueKind.Object } answer && answer.TryGetProperty("first", out var value) && value.ValueKind is System.Text.Json.JsonValueKind.True
            && AiCatalog.HidesCopilot(CliSettings.Load(cli.Environment).Ai, host.State))
        {
            await host.RequestAsync("setting", new { section = AiCatalog.DisableAiFeatures, value = true });
        }
    }

    /// <summary>Ends with the extension host's process, in case standard input stays open after it.</summary>
    private static async Task WatchHostAsync(int? processId, CancellationToken cancellationToken)
    {
        if (processId is null)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);
            return;
        }

        try
        {
            using var process = Process.GetProcessById(processId.Value);
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (Exception exp) when (exp is ArgumentException or InvalidOperationException or OperationCanceledException)
        {
        }
    }

    private sealed class CliLogProvider(Infrastructure.CliLog log) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CliLogger(log, categoryName);

        public void Dispose()
        {
        }
    }

    private sealed class CliLogger(Infrastructure.CliLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                log.Write($"{logLevel} {category}: {formatter(state, exception)}{(exception is null ? "" : Environment.NewLine + exception)}");
            }
        }
    }
}
