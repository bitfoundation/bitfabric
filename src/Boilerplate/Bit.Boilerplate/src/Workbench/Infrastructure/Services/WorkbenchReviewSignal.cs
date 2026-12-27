namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>Holds the agents that wait, for comments or for the user on a task, until a browser changes the review document.</summary>
public sealed class WorkbenchReviewSignal
{
    /// <summary>The longest a wait lasts before it returns empty.</summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(55);

    // Completed and replaced on every update of the document, which wakes the waiters.
    private TaskCompletionSource changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Wakes every waiter; the document host calls it for each update a browser sends.</summary>
    public void Pulse() => Interlocked.Exchange(ref changed, new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();

    /// <summary>Reads again after each change until the answer has something to tell, and returns the last one once the timeout passes.</summary>
    public async Task<TAnswer> WaitFor<TAnswer>(Func<Task<TAnswer>> read, Func<TAnswer, bool> hasNews, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + (timeout > MaxWait ? MaxWait : timeout);

        while (true)
        {
            var signal = Volatile.Read(ref changed).Task;
            var answer = await read();
            var remaining = deadline - DateTimeOffset.UtcNow;

            if (hasNews(answer) || remaining <= TimeSpan.Zero)
                return answer;

            // The delay's timer is cancelled as soon as the signal wins, so a busy review doesn't pile timers up.
            using (var delay = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                await Task.WhenAny(signal, Task.Delay(remaining, delay.Token));
                delay.Cancel();
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
