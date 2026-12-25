using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Spectre.Console;

namespace Bit.Cli.Projects;

/// <summary>
/// Signs the GitHub CLI in through the browser. gh runs without the terminal, so it doesn't wait for Enter: bit shows the code gh
/// copied, gives the user time to read it, and opens GitHub's page itself.
/// </summary>
public sealed partial class GitHubSignIn(CliServices cli, string directory)
{
    private const string DevicePage = "https://github.com/login/device";

    public Func<CancellationToken, Task> SkipRequested { get; init; } = WaitForEscapeAsync;

    public async Task<StepResult> LoginAsync(string withoutIt, string? scopes, CancellationToken cancellationToken)
    {
        await cli.Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["auth", "setup-git", "--hostname", "github.com", "--force"], WorkingDirectory = directory, Timeout = TimeSpan.FromMinutes(5) }, cancellationToken);

        string[] scope = scopes is null ? [] : ["--scopes", scopes];
        return await RunAsync(["auth", "login", "--web", "--clipboard", "--git-protocol", "https", "--hostname", "github.com", .. scope], $"gh auth login --web{(scopes is null ? "" : $" --scopes {scopes}")}", withoutIt, cancellationToken);
    }

    public Task<StepResult> AddScopeAsync(string withoutIt, string scope, CancellationToken cancellationToken)
        => RunAsync(["auth", "refresh", "--clipboard", "--hostname", "github.com", "--scopes", scope], $"gh auth refresh -h github.com -s {scope}", withoutIt, cancellationToken);

    private async Task<StepResult> RunAsync(string[] arguments, string followUp, string withoutIt, CancellationToken cancellationToken)
    {
        using var signIn = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var codeShown = 0;
        var opening = Task.CompletedTask;

        var login = cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "gh",
            Arguments = arguments,
            WorkingDirectory = directory,
            Timeout = TimeSpan.FromMinutes(15),
            OnOutputLine = line =>
            {
                if (OneTimeCodeRegex().Match(line) is not { Success: true } code || Interlocked.Exchange(ref codeShown, 1) is 1)
                    return;

                var copied = line.Contains("copied to clipboard", StringComparison.OrdinalIgnoreCase) ? " [grey](copied to the clipboard)[/]" : "";
                cli.Console.Out.MarkupLine($"    Enter [bold]{code.Value}[/]{copied} at {DevicePage}, which opens in your browser in a moment.");
                cli.Console.Out.MarkupLine($"    [grey]Press Esc to skip signing in; {Markup.Escape(withoutIt)}.[/]");
                opening = OpenPageAsync(signIn.Token);
            }
        }, signIn.Token);

        var skip = SkipRequested(signIn.Token);
        var skipped = await Task.WhenAny(login, skip) == skip && skip.IsCompletedSuccessfully;

        await signIn.CancelAsync();
        await opening;

        try
        {
            var result = await login;

            if (skipped is false)
                return result.Succeeded
                    ? StepResult.Succeeded("Signed in to GitHub")
                    : StepResult.Warning("Not signed in to GitHub", "the sign-in didn't finish", followUp);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
        }

        return StepResult.Warning("Skipped signing in to GitHub", "you pressed Esc", followUp);
    }

    private async Task OpenPageAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(cli.PromptNotice, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        ProjectRun.OpenInBrowser(cli, DevicePage);
    }

    public static async Task WaitForEscapeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (Console.IsInputRedirected is false && Console.KeyAvailable && Console.ReadKey(intercept: true).Key is ConsoleKey.Escape)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }
    }

    [GeneratedRegex(@"\b[A-Z0-9]{4}-[A-Z0-9]{4}\b")]
    private static partial Regex OneTimeCodeRegex();
}
