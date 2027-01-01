using System.CommandLine;

namespace Bit.Cli.Commands;

public static class UpdateCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var checkOption = new Option<bool>("--check") { Description = "Only print the newest version, which bit Boilerplate and the Bit.* packages share too, and change nothing." };
        var lockOption = new Option<string?>("--lock") { Description = "Run this project's commands with this bit from now on, and never move it: written into bit.json as cli.version. Default: this bit. It has to be one the project's bit Boilerplate works with. For one command only, set BIT_CLI_VERSION instead.", HelpName = "version", Arity = ArgumentArity.ZeroOrOne };
        var unlockOption = new Option<bool>("--unlock") { Description = "Take the lock out of this project's bit.json, so its commands run with the newest bit that works with it again." };

        var command = new Command("update", "Update bit to the newest version bit Fabric's release notes list that nuget.org has, a prerelease as well as a release. bit new does it by itself.")
        {
            checkOption,
            lockOption,
            unlockOption
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();

            var check = parseResult.GetValue(checkOption);
            var locks = parseResult.GetResult(lockOption) is not null;
            var unlocks = parseResult.GetValue(unlockOption);

            if ((check && (locks || unlocks)) || (locks && unlocks))
                return cli.UsageError("options-conflict", "--check, --lock and --unlock each do something else: pass one of them.");

            if (locks || unlocks)
                return await cli.SelfUpdate.LockAsync(cli.Environment.CurrentDirectory, parseResult.GetValue(lockOption), unlocks, cancellationToken);

            return await cli.SelfUpdate.UpdateAsync(check, cancellationToken);
        });

        return command;
    }
}
