namespace Bit.Cli.Extension;

/// <param name="Key">The name bit keeps the pick by, in ~/.bitplatform/settings.json.</param>
/// <param name="ExtensionId">Its id on the VS Code Marketplace, lower case.</param>
/// <param name="Account">What the user signs in with, and what it costs where its maker says so (read on 2026-12-08).</param>
/// <param name="BuiltIn">Part of VS Code itself, so never installed.</param>
/// <param name="IsMore">Behind "More", after the three most people pick from.</param>
/// <param name="AboutUrl">Its maker's page on using it in VS Code.</param>
public sealed record AiOption(string Key, string ExtensionId, string Name, string Maker, string Account, string AboutUrl, bool BuiltIn = false, bool IsMore = false)
{
    public string Icon => $"images/ai/{Key}.png";

    public string MarketplaceUrl => $"https://marketplace.visualstudio.com/items?itemName={ExtensionId}";
}

/// <summary>
/// The official AI coding extensions for VS Code, each published by its own maker. Behind More, Gemini Code Assist and Mistral
/// Vibe by their Marketplace installs, then Cline, Kiro and Kilo Code (vscode-extension.md, The AI extensions).
/// </summary>
public static class AiCatalog
{
    public static IReadOnlyList<AiOption> All { get; } =
    [
        new("copilot", "github.copilot-chat", "GitHub Copilot", "GitHub", "Built into VS Code. Signs in with GitHub, which has a free plan with monthly limits.", "https://code.visualstudio.com/docs/copilot/overview", BuiltIn: true),
        new("claude", "anthropic.claude-code", "Claude Code", "Anthropic", "Signs in with a paid Claude plan, Pro or higher.", "https://code.claude.com/docs/en/vs-code"),
        new("codex", "openai.chatgpt", "Codex", "OpenAI", "Signs in with your ChatGPT account. The free plan has limits.", "https://developers.openai.com/codex/ide"),
        new("gemini", "google.geminicodeassist", "Gemini Code Assist", "Google", "Signs in with your Google account.", "https://developers.google.com/gemini-code-assist/docs/set-up-gemini", IsMore: true),
        new("vibe", "mistralai.mistral-vibe-code", "Mistral Vibe", "Mistral AI", "Signs in with your Mistral account.", "https://docs.mistral.ai/vibe/code/vs-code-extension", IsMore: true),
        new("cline", "saoudrizwan.claude-dev", "Cline", "Cline", "Signs in with your Cline account, or an AI provider's key.", "https://docs.cline.bot/getting-started/installing-cline", IsMore: true),
        new("kiro", "kiro.kiro-for-vscode", "Kiro", "AWS", "Signs in with your Kiro account.", "https://kiro.dev/docs/extensions/vscode/", IsMore: true),
        new("kilo", "kilocode.kilo-code", "Kilo Code", "Kilo Code", "Signs in with your Kilo account, or an AI provider's key.", "https://kilo.ai/docs/code-with-ai/platforms/vscode", IsMore: true)
    ];

    public const string DisableAiFeatures = "chat.disableAIFeatures";

    /// <summary>VS Code's Language Models editor, where Copilot takes an API key, any provider's endpoint or a model on this computer.</summary>
    public const string ManageModels = "workbench.action.chat.manage";

    public const string OwnModelsUrl = "https://code.visualstudio.com/docs/agent-customization/model-providers";

    public static AiOption Copilot => All[0];

    /// <summary>
    /// Whether to hide VS Code's built-in AI, Copilot's, the first time bit's extension runs in a VS Code: unless the user
    /// picked Copilot or set it either way themselves, so the AI the user picks on bit's tab is the one in front of them
    /// (the founder, 2026-12-09). Picking Copilot brings it back.
    /// </summary>
    public static bool HidesCopilot(string? picked, VsCodeState state)
        => state.IsKnown && state.ChatDisabled is false && state.ChatDisabledSet is false && Find(picked)?.BuiltIn is not true;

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
