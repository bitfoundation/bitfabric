namespace Boilerplate.Workbench.Components.Pages.AppPages.AiChat;

/// <summary>The app's own AI chat on a page of its own, asked the question the Answer switch picks, which <c>WorkbenchAiChatHub</c> answers.</summary>
public partial class AiChatHost
{
    public const string PageKey = "ai-chat";
    public const string AnswerSwitch = "answer";
    public const string NothingAsked = "none";

    [AutoInject] private Boilerplate.Client.Core.ClientCoreSettings settings = default!;
    [AutoInject] private IndexedDb indexedDb = default!;

    private bool isReady;
    private string? question;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender is false) return;

        var answer = WorkbenchPageCatalog.Find(PageKey)!.Switches.Single().Resolve(Scenario);
        question = answer.Value is NothingAsked ? null : Localizer[answer.TextKey];

        // What an earlier view asked stays on the device (See AppAiChat.HistoryDatabase), and would stand above this view's question
        await indexedDb.DeleteDatabase("ai-chat-conversation");

        isReady = true;
        StateHasChanged();
    }
}
