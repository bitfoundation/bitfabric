//+:cnd:noEmit
using Boilerplate.Shared.Features.Chatbot;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages;

public partial class SystemPromptsPage
{
    [AutoInject] private IChatbotController chatbotController = default!;

    //#if (multitenant == true)
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    //#endif
    private List<SystemPromptDto>? systemPrompts;

    private BitDialog leaveDialog = default!;

    /// <summary>Each prompt's text as the server has it.</summary>
    private readonly Dictionary<PromptKind, string?> savedTexts = [];

    private bool HasUnsavedPrompt => systemPrompts?.Any(prompt => prompt.Markdown != savedTexts[prompt.PromptKind]) is true;

    private bool isLoading = true;

    private bool loadFailed;

    private string SubTitle
    {
        get
        {
            //#if (multitenant == true)
            if (CurrentTenant?.DisplayName is { } tenant)
                return Localizer[nameof(AppStrings.SystemPromptsOfTenantSubtitle), tenant];

            //#endif
            return Localizer[nameof(AppStrings.SystemPromptsSubTitle)];
        }
    }

    /// <summary>
    /// The tab header, localized rather than the raw enum member name - a tab that reads "AnalyzeProductImage" is
    /// neither spaced nor translatable. A new PromptKind falls back to its name until it gets its own key.
    /// </summary>
    private string GetPromptKindText(PromptKind promptKind) => promptKind switch
    {
        PromptKind.Support => Localizer[nameof(AppStrings.PromptKindSupport)],
        PromptKind.AnalyzeProductImage => Localizer[nameof(AppStrings.PromptKindAnalyzeProductImage)],
        _ => promptKind.ToString()
    };

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        await LoadSystemPrompts();
    }

    private async Task LoadSystemPrompts()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
        {
            (isLoading, loadFailed) = (false, true);
            return;
        }

        isLoading = true;

        try
        {
            systemPrompts = await chatbotController
                .WithQuery($"$orderby={nameof(SystemPromptDto.PromptKind)}")
                .GetSystemPrompts(CurrentCancellationToken);
            systemPrompts.ForEach(prompt => savedTexts[prompt.PromptKind] = prompt.Markdown);
            loadFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
            StateHasChanged();
        }
    }

    private async Task SaveChanges(SystemPromptDto systemPrompt)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            (await chatbotController.UpdateSystemPrompt(systemPrompt!, CurrentCancellationToken)).Patch(systemPrompt);
            savedTexts[systemPrompt.PromptKind] = systemPrompt.Markdown;
        }
    }

    private async Task ConfirmLeaving(LocationChangingContext context)
    {
        if (HasUnsavedPrompt && await leaveDialog.Show() is not BitDialogResult.Ok)
        {
            context.PreventNavigation();
        }
    }
}
