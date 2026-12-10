namespace Bit.Cli.Extension.Components.Parts;

/// <summary>What to write in the AI's chat, after Ask opened it or bit copied what to ask for a board or a page: bit never types there itself.</summary>
public partial class AskDialog
{
    private bool isOpen;
    private AskNote? note;

    private string AiName => Ai?.Name ?? L["your AI, mid-sentence"];

    private string Title => note switch
    {
        { Kind: AskNoteKind.Workbench } => L["Your Workbench isn't running"],
        { Kind: AskNoteKind.Delete } => L["Your AI deletes it"],
        { ChatOpened: true } => L["{0}'s chat is open", AiName],
        _ => L["Write it in {0}'s chat", AiName]
    };

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Actions.AskNoteShown += Show;
    }

    private void Show(AskNote shown) => _ = InvokeAsync(() =>
    {
        note = shown;
        isOpen = true;
        StateHasChanged();
    });

    private void HideWorkbenchNote(bool hidden) => Project.WorkbenchCopyNoteHidden = hidden;

    public override void Dispose()
    {
        Actions.AskNoteShown -= Show;
        base.Dispose();
    }
}
