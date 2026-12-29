using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Chatbot.Data;

/// <summary>
/// The stand-in for the app's <see cref="IChatbotController"/>, for the System prompts page - one prompt of each kind, a
/// shorter one in the shape a new app is seeded with (SystemPromptConfiguration) - the Support requests page and the chat's
/// contact form. What a view saves stays there.
/// </summary>
public sealed class WorkbenchChatbotController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchQueryStandIn(scenarioState, "chatbot"), IChatbotController
{
    private readonly List<SystemPromptDto> prompts =
    [
        new()
        {
            PromptKind = PromptKind.Support,
            Markdown = """
                You are {{AssistantName}}, the assistant of {{AppName}}.

                ## The app
                - It runs on phones, on computers and on the web: [website]({{WebAppUrl}}).
                - Only the `GetAppPages` tool knows the app's pages: call it before you name, link or open one.
                - A page that requires sign-in needs {{IsAuthenticated}} to be true. If it isn't, the `ShowSignInModal` tool lets the user sign in.

                ## Language
                - Respond in the language of the user's query. If it can't be told, use {{UserCulture}}.

                ## Scope
                - Help only with this app: its features, how to use it and support for it.
                - For anything else, say in one short sentence that it's outside what you help with.

                ## Answering
                - Write in markdown.
                - The user is on {{DeviceInfo}} in the {{UserTimeZoneId}} time zone, so tailor device-specific answers to that.
                - Never ask for passwords, PINs or codes, and if the user shares one, tell them not to.

                ## Problems
                - When the user reports an error, call the `CheckLastError` tool first, then give simple steps to fix it.
                - If it stays unresolved, offer the `RequestHumanFollowUp` form.
                """,
            Version = 1
        },
        new()
        {
            PromptKind = PromptKind.AnalyzeProductImage,
            Markdown = """
                You check the pictures an online shop adds to its products.

                ACCEPT a clear photo whose main subject is something a shop can sell, of any kind.

                REFUSE:
                - a screenshot, a document or a picture that is mostly text
                - a portrait, where the person is the subject
                - a picture too blurred or too dark to see the thing

                RESPONSE FORMAT:
                Return ONLY a JSON object with:
                - 'isProduct': boolean (true to accept the picture)
                - 'confidence': number between 0-1, how sure you are
                - 'alt': string, what the picture shows in one short sentence, for people who can't see it
                - 'reasoning': string, why, in one short sentence
                """,
            Version = 1
        }
    ];

    public Task<List<SystemPromptDto>> GetSystemPrompts(CancellationToken cancellationToken)
        // Every app is seeded with its prompts, so Empty has nothing of its own.
        => Load("prompts", () => Paged(prompts).Items.ToList(), () => Paged(prompts).Items.ToList(), cancellationToken);

    public Task<SystemPromptDto> UpdateSystemPrompt(SystemPromptDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var saved = Copy(dto);
            saved.Version++;
            prompts[prompts.FindIndex(prompt => prompt.PromptKind == dto.PromptKind)] = saved;
            return saved;
        }, cancellationToken);

    public Task<StartVoiceCallResponseDto> StartVoiceCall(StartVoiceCallRequestDto request, CancellationToken cancellationToken)
        => Save<StartVoiceCallResponseDto>(() => throw new BadRequestException(localizer[nameof(WorkbenchStrings.AiChatVoiceCallNote)]), cancellationToken);

    public Task<HumanFollowUpResponseDto> RequestHumanFollowUp(HumanFollowUpRequestDto request, CancellationToken cancellationToken)
        => Save(() => new HumanFollowUpResponseDto { Code = "AFC-23B" }, cancellationToken);

    public Task<PagedResponse<SupportRequestDto>> GetSupportRequests(CancellationToken cancellationToken)
        => Load("requests", () => Paged(Requests), NoRows<SupportRequestDto>, cancellationToken);

    public Task<SupportRequestDto> AnswerSupportRequest(AnswerSupportRequestDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var request = Requests.Single(request => request.Id == dto.Id);
            (request.Answer, request.AnsweredOn, request.IsAnswered, request.Version) = (dto.Answer, DateTimeOffset.UtcNow, true, request.Version + 1);
            return request;
        }, cancellationToken);

    public Task DeleteSupportRequest(Guid id, long version, CancellationToken cancellationToken)
        => Save(() => { Requests.RemoveAll(request => request.Id == id); }, cancellationToken);

    private List<SupportRequestDto> Requests => field ??= SupportRequestSamples.All(localizer);
}
