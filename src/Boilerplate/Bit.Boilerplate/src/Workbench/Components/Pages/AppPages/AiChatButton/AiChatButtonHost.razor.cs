namespace Boilerplate.Workbench.Components.Pages.AppPages.AiChatButton;

/// <summary>The app's own AI chat button in each of its states.</summary>
public partial class AiChatButtonHost
{
    [AutoInject] private Boilerplate.Client.Core.ClientCoreSettings settings = default!;

    private bool isInCall = true;
    private TimeSpan callTime = new(0, 2, 53);

    /// <summary>Someone speaks for six seconds, then two are silent.</summary>
    private bool IsVoiceHeard => callTime.Seconds % 8 < 6;

    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);

        if (firstRender) _ = CountCallTime();
    }

    private async Task CountCallTime()
    {
        try
        {
            using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));

            while (await timer.WaitForNextTickAsync(CurrentCancellationToken))
            {
                callTime += TimeSpan.FromSeconds(1);
                await InvokeAsync(StateHasChanged);
            }
        }
        catch (OperationCanceledException) { }
    }

    private void ToggleCall()
    {
        isInCall = isInCall is false;
        callTime = TimeSpan.Zero;
    }
}
