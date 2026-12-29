//+:cnd:noEmit
using Boilerplate.Shared.Features.Chatbot;

namespace Boilerplate.Server.Api.Features.Chatbot;

/// <summary>
/// More info at src/Server/Boilerplate.Server.Api/Features/Mappers.md
/// </summary>
[Mapper]
public static partial class ChatbotMapper
{
    public static partial IQueryable<SystemPromptDto> Project(this IQueryable<SystemPrompt> query);

    public static partial SystemPromptDto Map(this SystemPrompt source);
    public static partial SystemPrompt Map(this SystemPromptDto source);
    public static partial void Patch(this SystemPromptDto source, SystemPrompt destination);

    public static partial IQueryable<SupportRequestDto> Project(this IQueryable<SupportRequest> query);

    // A user's request keeps no email or phone number of its own: the account's are shown.
    [MapPropertyFromSource(nameof(SupportRequestDto.Name), Use = nameof(GetName))]
    [MapPropertyFromSource(nameof(SupportRequestDto.Email), Use = nameof(GetEmail))]
    [MapPropertyFromSource(nameof(SupportRequestDto.PhoneNumber), Use = nameof(GetPhoneNumber))]
    [MapPropertyFromSource(nameof(SupportRequestDto.IsAnswered), Use = nameof(GetIsAnswered))]
    public static partial SupportRequestDto Map(this SupportRequest source);

    private static string? GetName(SupportRequest request) => request.User == null ? null : request.User.FullName;

    private static string? GetEmail(SupportRequest request) => request.User == null ? request.Email : request.User.Email;

    private static string? GetPhoneNumber(SupportRequest request) => request.User == null ? request.PhoneNumber : request.User.PhoneNumber;

    private static bool GetIsAnswered(SupportRequest request) => request.AnsweredOn != null;
}
