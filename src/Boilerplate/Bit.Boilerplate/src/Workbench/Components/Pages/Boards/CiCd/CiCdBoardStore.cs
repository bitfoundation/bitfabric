namespace Boilerplate.Workbench.Components.Pages.Boards.CiCd;

/// <summary>
/// The setting the reader picked in the CI/CD board's naming visual, an index into CiCdFacts.Settings. It is saved, so a
/// reload shows the one they left.
/// </summary>
[BlexStore(Name = "ci-cd-board", Persist = true)]
public partial class CiCdBoardStore
{
    [BlexState] private int _setting;

    [BlexAction] private void OnPickSetting(int setting) => Setting = setting;
}
