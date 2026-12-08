namespace Bit.Cli.Extension;

/// <param name="Key">The name bit keeps the pick by, in ~/.bitplatform/settings.json.</param>
/// <param name="ExtensionId">Its id on the VS Code Marketplace, lower case.</param>
/// <param name="Account">What the user signs in with.</param>
/// <param name="BuiltIn">Part of VS Code itself, so never installed.</param>
/// <param name="IsMore">Behind "More", after the three most people pick from.</param>
public sealed record AiOption(string Key, string ExtensionId, string Name, string Maker, string Account, bool BuiltIn = false, bool IsMore = false)
{
    public string Icon => $"images/ai/{Key}.png";

    public string MarketplaceUrl => $"https://marketplace.visualstudio.com/items?itemName={ExtensionId}";
}

/// <summary>The official AI coding extensions for VS Code, each published by its own maker (vscode-extension.md, The AI extensions).</summary>
public static class AiCatalog
{
    public static IReadOnlyList<AiOption> All { get; } =
    [
        new("copilot", "github.copilot-chat", "GitHub Copilot", "GitHub", "your GitHub account", BuiltIn: true),
        new("claude", "anthropic.claude-code", "Claude Code", "Anthropic", "your Claude account"),
        new("codex", "openai.chatgpt", "Codex", "OpenAI", "your ChatGPT account"),
        new("gemini", "google.geminicodeassist", "Gemini Code Assist", "Google", "your Google account", IsMore: true),
        new("kiro", "kiro.kiro-for-vscode", "Kiro", "AWS", "your Kiro account", IsMore: true),
        new("cline", "saoudrizwan.claude-dev", "Cline", "Cline", "your Cline account or an AI provider's key", IsMore: true),
        new("vibe", "mistralai.mistral-vibe-code", "Mistral Vibe", "Mistral AI", "your Mistral account", IsMore: true)
    ];

    public static AiOption? Find(string? key) => All.FirstOrDefault(ai => string.Equals(ai.Key, key, StringComparison.OrdinalIgnoreCase));

    public static bool IsInstalled(AiOption ai, VsCodeState state) => ai.BuiltIn ? state.ChatDisabled is false : state.Has(ai.ExtensionId);

    /// <summary>
    /// The AI the user works with: the one they picked, or else the first installed of Claude Code, Codex and Copilot, which
    /// bit new installs or VS Code carries.
    /// </summary>
    public static AiOption? Current(string? picked, VsCodeState state)
    {
        if (Find(picked) is { } ai)
            return ai;

        if (state.IsKnown is false)
            return null;

        return new[] { "claude", "codex", "copilot" }.Select(Find).OfType<AiOption>().FirstOrDefault(option => IsInstalled(option, state));
    }
}
