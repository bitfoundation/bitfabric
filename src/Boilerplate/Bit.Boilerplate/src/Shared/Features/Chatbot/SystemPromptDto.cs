namespace Boilerplate.Shared.Features.Chatbot;

public class SystemPromptDto
{
    public PromptKind PromptKind { get; set; }

    /// <summary>The whole text goes to the model with every question, so its length is part of each answer's price.</summary>
    public const int MarkdownMaxLength = 20_000;

    [Required]
    public string? Markdown { get; set; }

    public long Version { get; set; }
}
