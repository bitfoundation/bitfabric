using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

/// <summary>A quiet copy button, like the one in the corner of a chat's code block: it says Copied for a moment, and nothing else.</summary>
public partial class CopyButton
{
    private static readonly TimeSpan confirmFor = TimeSpan.FromSeconds(2);

    private bool copied;
    private CancellationTokenSource? confirming;

    [Parameter, EditorRequired] public string Text { get; set; } = default!;

    private string Label => copied ? L["Copied"] : L["Copy"];

    private async Task CopyAsync()
    {
        await Actions.CopyAsync(Text);

        confirming?.Cancel();
        confirming = new();
        copied = true;
        StateHasChanged();

        try
        {
            await Task.Delay(confirmFor, confirming.Token);
            copied = false;
        }
        catch (TaskCanceledException)
        {
        }
    }

    public override void Dispose()
    {
        confirming?.Cancel();
        base.Dispose();
    }
}
