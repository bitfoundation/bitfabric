namespace Boilerplate.Shared.Features.Chatbot;

[AuthorizedApi]
[Route("api/v1/[controller]/[action]/")]
public interface IChatbotController : IAppController
{
    [HttpGet]
    Task<List<SystemPromptDto>> GetSystemPrompts(CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task<SystemPromptDto> UpdateSystemPrompt(SystemPromptDto dto, CancellationToken cancellationToken);

    [HttpPost]
    Task<StartVoiceCallResponseDto> StartVoiceCall(StartVoiceCallRequestDto request, CancellationToken cancellationToken);

    [HttpPost]
    Task<HumanFollowUpResponseDto> RequestHumanFollowUp(HumanFollowUpRequestDto request, CancellationToken cancellationToken);

    [HttpGet]
    Task<PagedResponse<SupportRequestDto>> GetSupportRequests(CancellationToken cancellationToken) => default!;

    [HttpPost]
    Task<SupportRequestDto> AnswerSupportRequest(AnswerSupportRequestDto dto, CancellationToken cancellationToken);

    [HttpDelete("{id}/{version}")]
    Task DeleteSupportRequest(Guid id, long version, CancellationToken cancellationToken);
}
