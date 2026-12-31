namespace Boilerplate.Shared.Features.Chatbot;

public enum PromptKind
{
    /// <summary>
    /// The system prompt is used to instruct the AI on how to behave as a support agent for the app users.
    /// </summary>
    Support = 0,

    /// <summary>
    /// Checks that a product's picture is a clear photo of something a shop sells, and writes its alt text.
    /// </summary>
    AnalyzeProductImage = 1
}
