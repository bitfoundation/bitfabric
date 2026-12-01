using System.CommandLine;

namespace Bit.Cli.Commands;

public static class UpdateCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var checkOption = new Option<bool>("--check") { Description = "Only print the newest version, which bit Boilerplate and the Bit.* packages share too, and change nothing." };

        var command = new Command("update", "Update bit to the newest version bit Fabric's release notes list that nuget.org has, a prerelease as well as a release. bit new does it by itself.")
        {
            checkOption
        };

        command.SetAction(async (parseResult, cancellationToken) => await services().SelfUpdate.UpdateAsync(parseResult.GetValue(checkOption), cancellationToken));

        return command;
    }
}
