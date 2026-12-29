using Boilerplate.Shared.Features.Chatbot;

namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>One support request, open while <see cref="Request"/> is set. The answer sent here is read in the AI chat, by the request's code.</summary>
public partial class SupportRequestPanel
{
    [AutoInject] private IChatbotController chatbotController = default!;

    /// <summary>What is typed as its answer stays on it, so closing the panel by mistake loses nothing.</summary>
    [Parameter] public SupportRequestDto? Request { get; set; }

    [Parameter] public EventCallback<SupportRequestDto?> RequestChanged { get; set; }

    /// <summary>It was answered or deleted.</summary>
    [Parameter] public EventCallback OnChanged { get; set; }

    private bool isDeleteDialogOpen;

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    private async Task SendAnswer(SupportRequestDto request)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await chatbotController.AnswerSupportRequest(new() { Id = request.Id, Answer = request.Answer, Version = request.Version }, CurrentCancellationToken);

        await RequestChanged.InvokeAsync(null);
        SnackBarService.Success(Localizer[nameof(AppStrings.SupportRequestAnswerSent), request.Code!]);
        await OnChanged.InvokeAsync();
    }

    private async Task DeleteRequest()
    {
        if (Request is not { } request || await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await chatbotController.DeleteSupportRequest(request.Id, request.Version, CurrentCancellationToken);

        await RequestChanged.InvokeAsync(null);
        await OnChanged.InvokeAsync();
    }
}
