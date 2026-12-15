using Bit.Fabric.Shared.Features.Chatbot;

namespace Bit.Fabric.Server.Api.Features.Chatbot;

/// <summary>
/// One prompt of each kind for the whole app: bit Fabric's AI chat is its own support assistant, the same for every
/// visitor and team, and only a global admin edits it (bitfabric-internal/specs/ai-chat.md).
/// </summary>
public class SystemPrompt
{
    public Guid Id { get; set; }

    public PromptKind PromptKind { get; set; }

    [Required]
    public string? Markdown { get; set; }

    public long Version { get; set; }
}
