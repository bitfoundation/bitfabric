using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// Opens the <see cref="ElevatedAccessModal"/> and reports whether the session was elevated. The code, the passkey
/// ceremony and the refresh all happen inside the modal (See <see cref="AuthManager.TryEnterElevatedAccessMode"/>).
/// </summary>
public partial class ElevatedAccessService
{
    [AutoInject] private BitModalService modalService = default!;

    private int waitingCallers;
    private Task<bool>? prompt;
    private Action<bool>? completePrompt;

    /// <summary>Callers that ask while the prompt is open share it and its answer.</summary>
    public async Task<bool> Show(CancellationToken cancellationToken, bool restoreFocus = true)
    {
        if (prompt is null or { IsCompleted: true })
        {
            prompt = Open(restoreFocus);
        }

        waitingCallers++;

        try
        {
            return await prompt.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            waitingCallers--;

            // The pages that asked to elevate can go away with the prompt still open, leaving nobody to answer it.
            if (waitingCallers is 0 && prompt.IsCompleted is false)
            {
                completePrompt?.Invoke(false);
            }
        }
    }

    private async Task<bool> Open(bool restoreFocus)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        BitModalReference? modalReference = null;

        void Complete(bool elevated)
        {
            tcs.TrySetResult(elevated);
            modalReference?.Close();
        }

        completePrompt = Complete;

        Dictionary<string, object> modalComponentParameters = new()
        {
            { nameof(ElevatedAccessModal.OnResult), (Action<bool>)Complete }
        };

        var modalParameters = new BitModalParameters
        {
            Draggable = true,
            TitleAriaId = "elevated-access-title",
            DragElementSelector = ".header-stack",
            NoRestoreFocus = restoreFocus is false,
            OnDismiss = EventCallback.Factory.Create<MouseEventArgs>(this, () => Complete(false))
        };

        modalReference = await modalService.Show<ElevatedAccessModal>(modalComponentParameters, modalParameters);

        // The callers may have gone away while it was opening.
        if (tcs.Task.IsCompleted)
        {
            modalReference.Close();
        }

        return await tcs.Task;
    }
}
