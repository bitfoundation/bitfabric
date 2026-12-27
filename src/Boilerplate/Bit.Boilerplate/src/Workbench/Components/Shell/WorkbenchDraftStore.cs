namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// What was typed in the review and on the Progress page and not sent yet, each field's by the key of what it is for
/// (see <see cref="WorkbenchDraft"/>). Saved for the browser's tab (WorkbenchStateStorage), so it is still there after a look at
/// another comment or page, a reload or a restart of the Workbench. A secret is never kept here.
/// </summary>
[BlexStore(Name = StoreName, Persist = true, Version = 1)]
public partial class WorkbenchDraftStore
{
    public const string StoreName = "workbench-drafts";

    // Drafts of comments and tasks deleted since are never asked for again, so only the newest are kept.
    private const int MaxDrafts = 50;

    // The one written last stands at the end.
    [BlexState] private WorkbenchDraft[] _drafts = [];

    public WorkbenchDraft? Find(string key) => Drafts.FirstOrDefault(draft => draft.Key == key);

    public string? TextOf(string key) => Find(key)?.Text;

    [BlexAction] private void OnWrite(string key, string? text) => Keep((Find(key) ?? new(key)) with { Text = text });

    [BlexAction] private void OnPick(string key, string[] options) => Keep((Find(key) ?? new(key)) with { Picked = options });

    [BlexAction] private void OnPin(string key, WorkbenchDraftPin pin) => Keep((Find(key) ?? new(key)) with { Pin = pin });

    [BlexAction] private void OnForget(string key) => Drafts = [.. Drafts.Where(draft => draft.Key != key)];

    private void Keep(WorkbenchDraft draft)
    {
        WorkbenchDraft[] kept = [.. Drafts.Where(other => other.Key != draft.Key), .. draft.IsEmpty ? Array.Empty<WorkbenchDraft>() : [draft]];

        Drafts = kept.Length > MaxDrafts ? kept[^MaxDrafts..] : kept;
    }
}
