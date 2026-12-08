using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Cli.Extension;

/// <summary>
/// The line bit's VS Code extension and <c>bit extension serve</c> talk over: one JSON message per line, bit's on standard
/// output and the extension's on standard input. bit asks the extension for what only VS Code can do, and the extension
/// tells bit what only VS Code knows: its state and the theme's colors.
/// </summary>
public sealed class VsCodeHost
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly TextWriter output;
    private readonly Lock writing = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> pending = new();
    private int lastId;

    public VsCodeHost(TextWriter output)
    {
        this.output = output;
    }

    public VsCodeState State { get; private set; } = new();

    public VsCodeTheme Theme { get; private set; } = new();

    /// <summary>Raised on a thread of its own whenever the state or the theme changes.</summary>
    public event Action? Changed;

    public void Send(object message)
    {
        var line = JsonSerializer.Serialize(message, Json);

        lock (writing)
        {
            output.WriteLine(line);
            output.Flush();
        }
    }

    public void SendReady(string url) => Send(new { bit = "ready", url });

    /// <summary>Asks the extension to do something only VS Code can; null when it doesn't answer, as when the window closes meanwhile.</summary>
    public async Task<JsonElement?> RequestAsync(string method, object? parameters = null, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        var id = Interlocked.Increment(ref lastId);
        var answer = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = answer;

        try
        {
            Send(new { bit = "request", id, method, @params = parameters });
            return await answer.Task.WaitAsync(timeout ?? RequestTimeout, cancellationToken);
        }
        catch (Exception exp) when (exp is TimeoutException or OperationCanceledException)
        {
            return null;
        }
        finally
        {
            pending.TryRemove(id, out _);
        }
    }

    /// <summary>Reads the extension's messages until standard input closes, which is how the extension says the window is gone.</summary>
    public async Task ReadAsync(TextReader input, CancellationToken cancellationToken)
    {
        while (cancellationToken.IsCancellationRequested is false)
        {
            var line = await input.ReadLineAsync(cancellationToken);

            if (line is null)
                break;

            Receive(line);
        }

        foreach (var answer in pending.Values)
        {
            answer.TrySetCanceled(CancellationToken.None);
        }
    }

    public void Receive(string line)
    {
        JsonElement message;

        try
        {
            message = JsonSerializer.Deserialize<JsonElement>(line);
        }
        catch (JsonException)
        {
            return;
        }

        if (message.ValueKind is not JsonValueKind.Object || message.TryGetProperty("bit", out var kind) is false)
            return;

        switch (kind.GetString())
        {
            case "response" when message.TryGetProperty("id", out var id) && id.TryGetInt32(out var number) && pending.TryGetValue(number, out var answer):
                answer.TrySetResult(message.TryGetProperty("result", out var result) ? result.Clone() : default);
                break;
            case "state":
                State = message.Deserialize<VsCodeState>(Json) ?? State;
                Changed?.Invoke();
                break;
            case "theme":
                Theme = message.Deserialize<VsCodeTheme>(Json) ?? Theme;
                Changed?.Invoke();
                break;
        }
    }
}

/// <summary>What the extension tells bit about the VS Code window it runs in.</summary>
public sealed record VsCodeState
{
    public string AppName { get; init; } = "Visual Studio Code";

    /// <summary><c>vscode</c>, <c>vscode-insiders</c>, or a fork's own, such as <c>cursor</c>.</summary>
    public string UriScheme { get; init; } = "vscode";

    public string? Version { get; init; }

    public string Language { get; init; } = "en";

    /// <summary>VS Code's <c>telemetry.telemetryLevel</c>: all, error, crash or off.</summary>
    public string TelemetryLevel { get; init; } = "all";

    /// <summary>VS Code's <c>chat.disableAIFeatures</c>, which turns its built-in chat, Copilot's, off.</summary>
    public bool ChatDisabled { get; init; }

    /// <summary>Whether the user's settings set <c>chat.disableAIFeatures</c> either way, rather than leaving VS Code's default.</summary>
    public bool ChatDisabledSet { get; init; }

    /// <summary>win32, darwin or linux.</summary>
    public string Platform { get; init; } = OperatingSystem.IsWindows() ? "win32" : OperatingSystem.IsMacOS() ? "darwin" : "linux";

    /// <summary>The window's remote, such as wsl, ssh-remote, dev-container or codespaces; null for a local window.</summary>
    public string? RemoteName { get; init; }

    /// <summary>The ids of the extensions installed in this VS Code, lower case.</summary>
    public IReadOnlyList<string> Extensions { get; init; } = [];

    /// <summary>VS Code's <c>window.zoomLevel</c>: 0 is 100%, and each level a fifth larger or smaller.</summary>
    public double ZoomLevel { get; init; }

    /// <summary>The name of the color theme, VS Code's <c>workbench.colorTheme</c>.</summary>
    public string? ColorTheme { get; init; }

    /// <summary>VS Code's <c>files.autoSave</c>: off, afterDelay, onFocusChange or onWindowChange.</summary>
    public string AutoSave { get; init; } = "off";

    /// <summary>VS Code's <c>editor.wordWrap</c>: off, on, wordWrapColumn or bounded.</summary>
    public string WordWrap { get; init; } = "off";

    /// <summary>Whether the state came from the extension, rather than being the defaults before its first message.</summary>
    public bool IsKnown { get; init; }

    public bool Has(string extensionId) => Extensions.Contains(extensionId, StringComparer.OrdinalIgnoreCase);

    public string PasteKeys => Platform is "darwin" ? "⌘V" : "Ctrl+V";
}

/// <summary>The theme of the window: its kind and the <c>--vscode-*</c> variables a webview gets.</summary>
public sealed record VsCodeTheme
{
    /// <summary>vscode-light, vscode-dark, vscode-high-contrast or vscode-high-contrast-light.</summary>
    public string Kind { get; init; } = "vscode-dark";

    public IReadOnlyDictionary<string, string> Vars { get; init; } = new Dictionary<string, string>();

    public bool IsDark => Kind is "vscode-dark" or "vscode-high-contrast";

    public bool IsHighContrast => Kind.StartsWith("vscode-high-contrast", StringComparison.Ordinal);
}
