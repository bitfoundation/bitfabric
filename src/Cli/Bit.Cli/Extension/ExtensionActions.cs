using System.Text.Json;
using Bit.BlazorUI;

namespace Bit.Cli.Extension;

/// <param name="Title">What happened, in a few words.</param>
/// <param name="Body">What the user does next, when there is something to do.</param>
public sealed record ExtensionNotice(string Title, string? Body, BitColor Color);

/// <summary>
/// What the pages ask VS Code to do through the extension (See <see cref="VsCodeHost"/>), and what each one tells the user
/// it did. One per page, so each page's notices show on it.
/// </summary>
public sealed class ExtensionActions(VsCodeHost host, ExtensionProject project)
{
    private readonly HashSet<string> installing = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    public event Action<ExtensionNotice>? Notified;

    public bool IsInstalling(AiOption ai) => installing.Contains(ai.Key);

    public void Pick(AiOption ai)
    {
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
                Notify(new($"{ai.Name} is installed", "Sign in to it when it asks.", BitColor.Success));
            }
            else
            {
                Notify(new($"{ai.Name} wasn't installed", "VS Code's Extensions view says why. Install it there, or try again.", BitColor.Warning));
            }
        }
        finally
        {
            installing.Remove(ai.Key);
            Changed?.Invoke();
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
        var change = isExample ? " Change it to what you need, then" : "";

        switch (ReadString(result, "how"))
        {
            case "filled":
                Notify(new($"It's in a new {ai.Name} chat", $"Read it.{change} Press Enter to send it.", BitColor.Info));
                break;
            case "copied":
                Notify(new($"Copied for {ai.Name}", $"Paste it into its chat with {host.State.PasteKeys}.{change} Press Enter to send it.", BitColor.Info));
                break;
            case "missing":
                Notify(new($"{ai.Name} isn't installed", "Install it under Pick your AI, or pick another.", BitColor.Warning));
                break;
            default:
                await CopyAsync(prompt);
                break;
        }
    }

    public async Task CopyAsync(string text)
    {
        await host.RequestAsync("copy", new { text });
        Notify(new("Copied", $"Paste it into your AI's chat with {host.State.PasteKeys}.", BitColor.Info));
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
