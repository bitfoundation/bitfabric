namespace Boilerplate.Shared.Features.Chatbot;

/// <summary>
/// A person's request for a human after the AI chat couldn't help (See <c>ChatbotController.RequestHumanFollowUp</c>). A
/// signed-in user's own email and phone number are used, so only an anonymous one gives them here.
/// </summary>
[DtoResourceType(typeof(AppStrings))]
public partial class HumanFollowUpRequestDto
{
    /// <summary>The model's summary of the conversation, as the person left it.</summary>
    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(2048, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.AiChatHumanFollowUpConversationSummary))]
    public string? ConversationSummary { get; set; }

    [EmailAddress(ErrorMessage = nameof(AppStrings.EmailAddressAttribute_ValidationError))]
    [MaxLength(256, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Email))]
    public string? Email { get; set; }

    [Phone(ErrorMessage = nameof(AppStrings.PhoneAttribute_ValidationError))]
    [MaxLength(32, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.PhoneNumber))]
    public string? PhoneNumber { get; set; }
}

public partial class HumanFollowUpResponseDto
{
    /// <summary>What the person reads the team's answer with in the chat, such as AFC-23B.</summary>
    public string? Code { get; set; }
}
