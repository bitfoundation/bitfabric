using System.Text.Json;
using Bit.BlazorUI;
using Bit.Cli.Trust;
using Microsoft.Extensions.Localization;

namespace Bit.Cli.Extension;

/// <param name="Title">What happened, in a few words.</param>
/// <param name="Body">What the user does next, when there is something to do.</param>
public sealed record ExtensionNotice(string Title, string? Body, BitColor Color);

public enum AskNoteKind
{
    /// <summary>One of the examples, to write in the user's own words.</summary>
    Example,

    /// <summary>A prompt to write as it is, such as running the app.</summary>
    Prompt,

    /// <summary>What to ask for a board or a page of a Workbench that isn't running, which was copied.</summary>
    Workbench,

    /// <summary>What to ask to delete a board or a page, which was copied: the AI deletes it.</summary>
    Delete
}

/// <summary>What the user writes in their AI's chat themselves, which a dialog shows them: bit never types into it.</summary>
/// <param name="Text">The words to write there, which the dialog can copy; for a Workbench, bit copied them already.</param>
/// <param name="ChatOpened">Whether the AI's chat opened, for the dialog to say so.</param>
public sealed record AskNote(AskNoteKind Kind, string Text, bool ChatOpened = false);

/// <summary>
/// What the pages ask VS Code to do through the extension (See <see cref="VsCodeHost"/>), and what each one tells the user
/// it did. One per page, so each page's notices show on it.
/// </summary>
public sealed class ExtensionActions(CliServices cli, VsCodeHost host, ExtensionProject project, IStringLocalizer<ExtensionStrings> localizer)
{
    private readonly HashSet<string> installing = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    public event Action<ExtensionNotice>? Notified;

    public event Action<AskNote>? AskNoteShown;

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

    /// <summary>
    /// An API key, models like DeepSeek's or one on this computer: GitHub Copilot takes them all with no plan of its own, so
    /// it becomes the user's AI and VS Code opens where they add the model (the founder, 2026-12-10).
    /// </summary>
    public async Task AddOwnModelAsync()
    {
        await PickAsync(AiCatalog.Copilot);
        await RunCommandAsync(AiCatalog.ManageModels);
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

    public async Task<bool> OpenChatAsync(AiOption ai)
    {
        return Read(await host.RequestAsync("openChat", new { ai = ai.Key, id = ai.ExtensionId }), "opened") is true;
    }

    public async Task ShowExtensionAsync(AiOption ai)
    {
        await host.RequestAsync("showExtension", new { id = ai.ExtensionId });
    }

    /// <summary>
    /// Opens the chat of the AI the user works with and shows them what to write there. bit never types into it, nor copies
    /// anything unasked: the user writes it, or copies it from the dialog (vscode-extension.md, Opening the AI's chat).
    /// </summary>
    public async Task AskAsync(string prompt, bool isExample = false)
    {
        var opened = AiCatalog.Current(project.PickedAi, host.State) is { } ai && await OpenChatAsync(ai);

        AskNoteShown?.Invoke(new(isExample ? AskNoteKind.Example : AskNoteKind.Prompt, prompt, ChatOpened: opened));
    }

    /// <summary>
    /// Copies <paramref name="ask"/>, what to ask the user's AI for a board or a page, such as "Open the board “Payments”" for
    /// one whose Workbench doesn't run or "Delete the board “Payments”", and says where to paste it, until the user turns that
    /// note off.
    /// </summary>
    public async Task CopyForWorkbenchAsync(string ask, AskNoteKind kind = AskNoteKind.Workbench)
    {
        await CopyAsync(ask);

        if (project.WorkbenchCopyNoteHidden is false)
        {
            AskNoteShown?.Invoke(new(kind, ask));
        }
    }

    /// <summary>Copies <paramref name="text"/> at the user's click; the button that asked says Copied for a moment.</summary>
    public async Task CopyAsync(string text)
    {
        // The mark that keeps a path left to right on a Persian or an Arabic page isn't part of the prompt.
        await host.RequestAsync("copy", new { text = text.Replace("\u200E", "") });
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
}
