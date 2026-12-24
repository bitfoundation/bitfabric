namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>
/// What the reader picked in the offline data board's visuals, each an index into OfflineDataFacts. It is saved, so a reload
/// shows them as they were left.
/// </summary>
[BlexStore(Name = "offline-data-board", Persist = true)]
public partial class OfflineDataBoardStore
{
    [BlexState] private bool _isOffline;
    [BlexState] private int _step;
    [BlexState] private int _piece;
    [BlexState] private int _screen;
    [BlexState] private int _mine;
    [BlexState] private int _other;
    [BlexState] private bool _otherIsLater = true;
    [BlexState] private bool _keepsLatestTitle;
    [BlexState] private int _recipe;
    [BlexState] private int _field;
    [BlexState] private int _cleanup;

    [BlexAction] private void OnSetIsOffline(bool isOffline) => IsOffline = isOffline;

    [BlexAction] private void OnSetStep(int step) => Step = step;

    [BlexAction] private void OnSetPiece(int piece) => Piece = piece;

    [BlexAction] private void OnSetScreen(int screen) => Screen = screen;

    [BlexAction] private void OnSetMine(int change) => Mine = change;

    [BlexAction] private void OnSetOther(int change) => Other = change;

    [BlexAction] private void OnSetOtherIsLater(bool otherIsLater) => OtherIsLater = otherIsLater;

    [BlexAction] private void OnSetKeepsLatestTitle(bool keepsLatestTitle) => KeepsLatestTitle = keepsLatestTitle;

    [BlexAction] private void OnSetRecipe(int step) => Recipe = step;

    [BlexAction] private void OnSetField(int change) => Field = change;

    [BlexAction] private void OnSetCleanup(int moment) => Cleanup = moment;
}
