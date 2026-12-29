namespace Boilerplate.Shared.Features.Chatbot;

/// <summary>A request for a person made in the AI chat, as the team sees it (See SupportRequestsPage).</summary>
public partial class SupportRequestDto
{
    public const int MaxAnswerLength = 8192;

    public Guid Id { get; set; }

    public string? Code { get; set; }

    /// <summary>Null for somebody who wasn't signed in, or a user without a name.</summary>
    public string? Name { get; set; }

    public string? Email { get; set; }

    public string? PhoneNumber { get; set; }

    public string? Summary { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    public bool IsAnswered { get; set; }

    /// <summary>In markdown.</summary>
    public string? Answer { get; set; }

    public DateTimeOffset? AnsweredOn { get; set; }

    public long Version { get; set; }
}

[DtoResourceType(typeof(AppStrings))]
public partial class AnswerSupportRequestDto
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(SupportRequestDto.MaxAnswerLength, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.SupportRequestAnswer))]
    public string? Answer { get; set; }

    public long Version { get; set; }
}
