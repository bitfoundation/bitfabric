using Bit.Fabric.Shared.Features.Chatbot;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Chatbot.Data;

/// <summary>
/// The stand-in for the app's <see cref="IChatbotController"/>, for the System prompts page: one prompt of each kind, as a
/// new app is seeded with. What a view saves stays there.
/// </summary>
public sealed class WorkbenchChatbotController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "chatbot"), IChatbotController
{
    private readonly List<SystemPromptDto> prompts =
    [
        new()
        {
            PromptKind = PromptKind.Support,
            Markdown = """
                # Role
                You are the support assistant of this app. Answer in the user's language, in short, plain sentences.

                # Rules
                - Answer only about the app and the user's own account.
                - When you don't know, say so and offer to pass the question to the team.
                - Never ask for a password or a code.
                """,
            Version = 1
        },
        new()
        {
            PromptKind = PromptKind.AnalyzeProductImage,
            Markdown = """
                Describe the product in the image in one sentence, then list its color, brand and condition.
                Write nothing you can't see in the image.
                """,
            Version = 1
        }
    ];

    public Task<List<SystemPromptDto>> GetSystemPrompts(CancellationToken cancellationToken)
        => Load("prompts", () => Paged(prompts).Items.ToList(), () => [], cancellationToken);

    public Task<SystemPromptDto> UpdateSystemPrompt(SystemPromptDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var saved = Copy(dto);
            saved.Version++;
            prompts[prompts.FindIndex(prompt => prompt.PromptKind == dto.PromptKind)] = saved;
            return saved;
        }, cancellationToken);

    public Task<StartVoiceCallResponseDto> StartVoiceCall(StartVoiceCallRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task RequestHumanFollowUp(HumanFollowUpRequestDto request, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();
}
