using System.CommandLine;
using Bit.Cli.Projects;

namespace Bit.Cli.Commands;

public static class HookCommand
{
    public const string Name = "hook";

    public static Command Create(Func<CliServices> services)
    {
        var preCommit = new Command("pre-commit", "Stop a commit that stages a .env file, a key, a token of a known service, a file over 10 MB or Playwright MCP's screenshots. The pre-commit hook runs it.");

        preCommit.SetAction((_, cancellationToken) => new GitHooks(services()).PreCommitAsync(cancellationToken));

        var remoteArgument = new Argument<string>("remote") { Description = "The remote's name, or its address when it has none." };
        var urlArgument = new Argument<string>("url") { Description = "The remote's address." };

        var prePush = new Command("pre-push", "Stop a push whose commits add what pre-commit stops, and, to a public repository, a line that starts with the bit:private marker. It reads the refs it pushes from standard input, as git gives them. The pre-push hook runs it.")
        {
            remoteArgument,
            urlArgument
        };

        prePush.SetAction((parseResult, cancellationToken) =>
        {
            var cli = services();
            return new GitHooks(cli).PrePushAsync(parseResult.GetValue(remoteArgument)!, parseResult.GetValue(urlArgument)!, cli.ReadStandardInput(), cancellationToken);
        });

        return new Command(Name, "Run the checks of the project's git hooks, which bit new and bit setup write into the repository's own hooks folder. Each exits with 3 to stop git, and says nothing when all is well.")
        {
            preCommit,
            prePush
        };
    }
}
