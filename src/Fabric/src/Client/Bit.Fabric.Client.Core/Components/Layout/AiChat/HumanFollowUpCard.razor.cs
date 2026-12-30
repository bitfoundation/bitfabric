using Bit.Fabric.Shared.Features.Chatbot;

namespace Bit.Fabric.Client.Core.Components.Layout.AiChat;

/// <summary>
/// Shown when the chatbot could not resolve the user's issue (See <c>AppChatbot.RequestHumanFollowUp</c>), drafted with the
/// model's summary of the conversation. A signed-in user is already known, so only an anonymous one is asked for contact
/// details.
/// </summary>
public partial class HumanFollowUpCard
{
    [CascadingParameter] public UserDto? CurrentUser { get; set; }

    [AutoInject] private IChatbotController chatbotController = default!;

    /// <summary>The model's draft, in the user's language.</summary>
    [Parameter] public string? ConversationSummary { get; set; }

    /// <summary>The code of the request sent from this card, in this visit or one before it: the form gives way to it.</summary>
    [Parameter] public string? Code { get; set; }

    /// <summary>Keeps the code with the conversation, so it's still there once the app reloads it.</summary>
    [Parameter] public EventCallback<string> OnSent { get; set; }

    private readonly FollowUpRequest request = new();

    /// <summary>The code of what was sent just now, ahead of <see cref="Code"/> coming back from the conversation.</summary>
    private string? sentCode;

    private bool isSending;

    /// <summary>The name with where the answer goes: the account's email, or else its phone number.</summary>
    private string? SignedInAs => (CurrentUser?.Email ?? CurrentUser?.PhoneNumber) is { } contact && string.IsNullOrWhiteSpace(CurrentUser?.FullName) is false
        ? $"{CurrentUser.FullName} ({contact})"
        : CurrentUser?.DisplayName;

    protected override async Task OnInitAsync()
    {
        request.ConversationSummary = ConversationSummary;

        await base.OnInitAsync();
    }

    protected override async Task OnParamsSetAsync()
    {
        // CurrentUser cascades, so a sign in or out while the card is open changes what it asks for.
        request.IsSignedIn = CurrentUser is not null;

        await base.OnParamsSetAsync();
    }

    /// <summary>
    /// The server keeps the request and emails the team about it (See <c>ChatbotController.RequestHumanFollowUp</c>), and only
    /// once it has does the card say it was sent. A signed-in user's own details are the server's to read.
    /// </summary>
    private async Task Send()
    {
        if (isSending) return;

        isSending = true;

        try
        {
            sentCode = (await chatbotController.RequestHumanFollowUp(new()
            {
                ConversationSummary = request.ConversationSummary,
                Email = CurrentUser is null ? request.Email : null,
                PhoneNumber = CurrentUser is null ? request.PhoneNumber : null
            }, CurrentCancellationToken)).Code;
        }
        finally
        {
            isSending = false;
        }

        await OnSent.InvokeAsync(sentCode);
    }

    [DtoResourceType(typeof(AppStrings))]
    public class FollowUpRequest : IValidatableObject
    {
        [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
        [Display(Name = nameof(AppStrings.AiChatHumanFollowUpConversationSummary))]
        public string? ConversationSummary { get; set; }

        [EmailAddress(ErrorMessage = nameof(AppStrings.EmailAddressAttribute_ValidationError))]
        [Display(Name = nameof(AppStrings.Email))]
        public string? Email { get; set; }

        [Phone(ErrorMessage = nameof(AppStrings.PhoneAttribute_ValidationError))]
        [Display(Name = nameof(AppStrings.PhoneNumber))]
        public string? PhoneNumber { get; set; }

        /// <summary>A signed-in user's own contact details are used, so none are asked for.</summary>
        public bool IsSignedIn { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (IsSignedIn is false && string.IsNullOrWhiteSpace(Email) && string.IsNullOrWhiteSpace(PhoneNumber))
                yield return new ValidationResult(
                    errorMessage: nameof(AppStrings.EitherProvideEmailOrPhoneNumber),
                    memberNames: [nameof(Email), nameof(PhoneNumber)]
                );
        }
    }
}
