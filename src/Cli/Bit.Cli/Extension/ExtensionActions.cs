using System.Text.Json;
using Bit.BlazorUI;
using Bit.Cli.Trust;
using Microsoft.Extensions.Localization;

namespace Bit.Cli.Extension;

/// <param name="Title">What happened, in a few words.</param>
/// <param name="Body">What the user does next, when there is something to do.</param>
public sealed record ExtensionNotice(string Title, string? Body, BitColor Color);

/// <summary>
/// What the pages ask VS Code to do through the extension (See <see cref="VsCodeHost"/>), and what each one tells the user
/// it did. One per page, so each page's notices show on it.
/// </summary>
public sealed class ExtensionActions(CliServices cli, VsCodeHost host, ExtensionProject project, IStringLocalizer<ExtensionStrings> localizer)
{
    private readonly HashSet<string> installing = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    public event Action<ExtensionNotice>? Notified;

    public bool IsInstalling(AiOption ai) => installing.Contains(ai.Key);

    /// <summary>Makes <paramref name="ai"/> the user's AI; Copilot's chat comes back into VS Code when it was hidden.</summary>
    public async Task PickAsync(AiOption ai)
    {
        if (ai.BuiltIn && host.State.ChatDisabled)
        {
            await ChangeSettingAsync(AiCatalog.DisableAiFeatures, false);
        }

        project.PickedAi = ai.Key;
        Changed?.Invoke();
    }

    public async Task InstallAsync(AiOption ai)
    {
        if (installing.Add(ai.Key) is false)
            return;

        Changed?.Invoke();

        try
        {
            var result = await host.RequestAsync("install", new { id = ai.ExtensionId }, timeout: TimeSpan.FromMinutes(5));

            if (Read(result, "installed") is true)
            {
                project.PickedAi = ai.Key;
                TrustTheProject(ai);
                Notify(new(localizer["{0} is installed", ai.Name], localizer["Sign in to it when it asks."], BitColor.Success));
            }
            else
            {
                Notify(new(localizer["{0} wasn't installed", ai.Name], localizer["VS Code's Extensions view says why. Install it there, or try again."], BitColor.Warning));
            }
        }
        finally
        {
            installing.Remove(ai.Key);
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Trusts the project's folder for an AI just installed, as <c>bit new</c> does for those in VS Code or on the computer, so
    /// its first chat doesn't ask whether to trust it. It runs nowhere yet, so its settings file may not exist.
    /// </summary>
    private void TrustTheProject(AiOption ai)
    {
        TrustWriter? writer = ai.Key switch
        {
            "claude" => new ClaudeCodeTrust(),
            "codex" => new CodexTrust(),
            _ => null
        };

        if (writer?.Trust(new TrustContext(cli.Environment, cli.Runner), project.WorkingTree ?? project.Folder, beforeItsFirstRun: true) is { } outcome)
        {
            cli.Log.Write($"{outcome.Tool}: {outcome.Kind} {outcome.Detail}");
        }
    }

    public async Task OpenChatAsync(AiOption ai)
    {
        await host.RequestAsync("openChat", new { ai = ai.Key, id = ai.ExtensionId });
    }

    public async Task ShowExtensionAsync(AiOption ai)
    {
        await host.RequestAsync("showExtension", new { id = ai.ExtensionId });
    }

    /// <summary>Hands <paramref name="prompt"/> to the AI the user works with: a new chat with it filled in, or copied where the AI has no way in.</summary>
    public async Task AskAsync(string prompt, bool isExample = false)
    {
        if (AiCatalog.Current(project.PickedAi, host.State) is not { } ai)
        {
            await CopyAsync(prompt);
            return;
        }

        var result = await host.RequestAsync("ask", new { ai = ai.Key, id = ai.ExtensionId, name = ai.Name, prompt });
        switch (ReadString(result, "how"))
        {
            case "filled":
                Notify(new(localizer["It's in a new {0} chat", ai.Name], isExample ? localizer["Read it, change it to what you need, then press Enter to send it."] : localizer["Read it, then press Enter to send it."], BitColor.Info));
                break;
            case "copied":
                Notify(new(localizer["Copied for {0}", ai.Name], isExample
                    ? localizer["Paste it into its chat with {0}, change it to what you need, then press Enter to send it.", host.State.PasteKeys]
                    : localizer["Paste it into its chat with {0}, then press Enter to send it.", host.State.PasteKeys], BitColor.Info));
                break;
            case "missing":
                Notify(new(localizer["{0} isn't installed", ai.Name], localizer["Install it under Pick your AI, or pick another."], BitColor.Warning));
                break;
            default:
                await CopyAsync(prompt);
                break;
        }
    }

    public async Task CopyAsync(string text)
    {
        await host.RequestAsync("copy", new { text });
        Notify(new(localizer["Copied"], localizer["Paste it into your AI's chat with {0}.", host.State.PasteKeys], BitColor.Info));
    }

    /// <summary>Runs one of the VS Code commands the extension lets the pages run, such as picking a theme.</summary>
    public async Task RunCommandAsync(string command)
    {
        await host.RequestAsync("command", new { command });
    }

    /// <summary>Changes one of the VS Code settings the extension lets the pages change, for every window.</summary>
    public async Task ChangeSettingAsync(string section, object value)
    {
        await host.RequestAsync("setting", new { section, value });
    }

    public async Task OpenAsync(string url)
    {
        await host.RequestAsync("openExternal", new { url });
    }

    public async Task OpenTabAsync()
    {
        await host.RequestAsync("openTab");
    }

    public void Notify(ExtensionNotice notice) => Notified?.Invoke(notice);

    private static bool? Read(JsonElement? result, string name)
        => result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) && property.ValueKind is JsonValueKind.True or JsonValueKind.False ? property.GetBoolean() : null;

    private static string? ReadString(JsonElement? result, string name)
        => result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) && property.ValueKind is JsonValueKind.String ? property.GetString() : null;
}
