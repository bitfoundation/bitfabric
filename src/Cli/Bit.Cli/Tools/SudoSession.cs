using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

/// <summary>Renews sudo's permission, which ends after a few minutes, so it doesn't ask for the password again until this is disposed.</summary>
public sealed class SudoSession : IAsyncDisposable
{
    private readonly CancellationTokenSource done = new();

    private readonly Task renewing;

    public SudoSession(IProcessRunner runner)
    {
        renewing = RenewAsync(runner, done.Token);
    }

    public async ValueTask DisposeAsync()
    {
        await done.CancelAsync();
        await renewing;
        done.Dispose();
    }

    private static async Task RenewAsync(IProcessRunner runner, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
                await runner.RunAsync(new ProcessSpec { FileName = "sudo", Arguments = ["-n", "-v"], Timeout = TimeSpan.FromSeconds(10) }, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
