using Microsoft.AspNetCore.Components;

namespace Boilerplate.Client.Windows.Infrastructure.WebView;

internal sealed class WindowsFormsDispatcher(Control dispatchThreadControl) : Dispatcher
{
    public override bool CheckAccess() => dispatchThreadControl.InvokeRequired is false;

    public override Task InvokeAsync(Action workItem) => InvokeAsyncCore(() =>
    {
        workItem();
        return Task.FromResult(true);
    });

    public override Task InvokeAsync(Func<Task> workItem) => InvokeAsyncCore(async () =>
    {
        await workItem().ConfigureAwait(false);
        return true;
    });

    public override Task<TResult> InvokeAsync<TResult>(Func<TResult> workItem) => InvokeAsyncCore(() => Task.FromResult(workItem()));

    public override Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> workItem) => InvokeAsyncCore(workItem);

    private async Task<TResult> InvokeAsyncCore<TResult>(Func<Task<TResult>> workItem)
    {
        if (CheckAccess())
            return await workItem().ConfigureAwait(false);

        var completion = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatchThreadControl.BeginInvoke(async () =>
        {
            try
            {
                completion.TrySetResult(await workItem().ConfigureAwait(false));
            }
            catch (Exception exp)
            {
                completion.TrySetException(exp);
            }
        });
        return await completion.Task.ConfigureAwait(false);
    }
}
