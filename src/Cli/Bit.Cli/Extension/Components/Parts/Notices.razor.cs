using Bit.BlazorUI;

namespace Bit.Cli.Extension.Components.Parts;

/// <summary>What the last action did and what to do next, at the bottom of the page.</summary>
public partial class Notices
{
    private BitSnackBar? snackBar;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Actions.Notified += Show;
    }

    private void Show(ExtensionNotice notice) => _ = InvokeAsync(() => snackBar?.Show(notice.Title, notice.Body, notice.Color) ?? Task.CompletedTask);

    public override void Dispose()
    {
        Actions.Notified -= Show;
        base.Dispose();
    }
}
