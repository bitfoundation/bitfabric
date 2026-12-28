using Bit.Cli.Licensing;

namespace Bit.Cli.Extension;

public enum LicenseNoticeKind
{
    TrialEnding,
    TrialEnded,
    LicenseEnding,
    LicenseInGrace,
    LicenseEnded,
    NoLicense
}

public enum LicenseWait
{
    Got,
    Refused,
    NoneCame
}

/// <param name="Ends">When the trial or the license ends.</param>
/// <param name="WorksUntil">When bit stops, for a license that has ended but still works.</param>
/// <param name="Link">The page on bitfabric.co that makes the project its license once the user signs in; null when another license wouldn't help.</param>
/// <param name="Reason">What to do then, as bit's commands say it, in English.</param>
public sealed record LicenseNotice(LicenseNoticeKind Kind, DateTimeOffset? Ends, DateTimeOffset? WorksUntil, string? Link, string? Reason);

/// <summary>
/// The project's license, as bit's own commands check it (<see cref="LicenseCheck"/>): nothing for the first two weeks of
/// a trial, then when it ends, and once it has ended or the license is about to, the link that gets the project its license.
/// After the user opens the link, bit waits for the license and saves it in bit.json, as <c>bit</c> does in a terminal.
/// </summary>
public sealed class ExtensionLicense(CliServices cli, ExtensionProject project) : IDisposable
{
    private readonly LicenseCheck check = new(cli);
    private readonly CancellationTokenSource stopping = new();
    private Task? waiting;

    public LicenseNotice? Notice { get; private set; }

    public bool IsWaiting => waiting is { IsCompleted: false };

    /// <summary>Raised when the notice changes, and with how a wait for the license ended.</summary>
    public event Action<LicenseWait?>? Changed;

    public async Task RefreshAsync()
    {
        try
        {
            Notice = await FindAsync(stopping.Token);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            cli.Log.Write($"Couldn't check the project's license: {exp}");
            Notice = null;
        }

        Changed?.Invoke(null);
    }

    /// <summary>Waits for the license the user gets on bitfabric.co, once they have opened the link.</summary>
    public void WaitForLicense()
    {
        if (IsWaiting is false)
        {
            waiting = WaitAsync(stopping.Token);
            Changed?.Invoke(null);
        }
    }

    private async Task<LicenseNotice?> FindAsync(CancellationToken cancellationToken)
    {
        if (BitJsonFile.Find(project.Directory) is not { ProjectId: not null } bitJson || LicenseCheck.IsLicensed(bitJson) is false)
            return null;

        var status = await check.EvaluateAsync(bitJson, bitJson.License, cancellationToken);

        if (status.Lines.LastOrDefault() is not { } line || (line.Link is null && status.Stops is false))
            return null;

        var (text, link) = await check.CompleteAsync(bitJson, status, line, waits: true, cancellationToken);

        var now = cli.License.Clock.GetUtcNow();
        var kind = status.License switch
        {
            { IsTrial: true } => status.Stops ? LicenseNoticeKind.TrialEnded : LicenseNoticeKind.TrialEnding,
            { } when status.Stops => LicenseNoticeKind.LicenseEnded,
            { } license when now >= license.Expires => LicenseNoticeKind.LicenseInGrace,
            { } => LicenseNoticeKind.LicenseEnding,
            null => LicenseNoticeKind.NoLicense
        };

        return new(kind, status.License?.Expires, status.License?.Expires + LicenseCheck.Grace, link, link is null ? text : null);
    }

    private async Task WaitAsync(CancellationToken cancellationToken)
    {
        var until = cli.License.Clock.GetUtcNow() + cli.License.WaitLimit;
        LicenseStatus? got = null;
        var outcome = LicenseWait.NoneCame;

        try
        {
            while (got is null && cli.License.Clock.GetUtcNow() < until)
            {
                await Task.Delay(cli.License.PollInterval, cancellationToken);

                if (BitJsonFile.Find(project.Directory) is { } bitJson)
                {
                    got = await check.ClaimAsync(bitJson, cancellationToken);
                }
            }

            Notice = await FindAsync(cancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            cli.Log.Write($"Couldn't get the project's license: {exp}");
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (got is not null)
        {
            outcome = got.Stops ? LicenseWait.Refused : LicenseWait.Got;
        }

        // The pages draw again on Changed, while this task is still running.
        waiting = null;
        Changed?.Invoke(outcome);
    }

    public void Dispose()
    {
        stopping.Cancel();
        stopping.Dispose();
    }
}
