using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class LicenseCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var licenseArgument = new Argument<string?>("license") { Description = "A license from app.bitfabric.co/license to save in bit.json, after bit checks that it is this project's. Without it, bit shows the project's license and the link that gets it one.", Arity = ArgumentArity.ZeroOrOne };
        var sameProjectOption = new Option<bool>("--same-project") { Description = "When the license names another repository's first commit: this is the same project in a new repository, and it keeps its id." };
        var newAppOption = new Option<bool>("--new-app") { Description = "When the license names another repository's first commit: this is a new app, and it gets an id of its own." };
        var projects = new ProjectOptions();

        var command = new Command("license", "Show the project's license, or save one in its bit.json.")
        {
            licenseArgument,
            sameProjectOption,
            newAppOption
        };

        projects.AddTo(command, projects.Project);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var check = new LicenseCheck(cli);

            if (BitJsonFile.Find(projects.Folder(parseResult, cli)) is not { } bitJson)
                return cli.UsageError("not-a-project", "There's no bit.json here or in a folder above that bit can read. If it has merge conflict marks, solve them first.");

            if (parseResult.GetValue(licenseArgument)?.Trim() is { Length: > 0 } given)
            {
                var givenStatus = await check.EvaluateAsync(bitJson, given, cancellationToken, given: true);

                if (givenStatus.Stops)
                {
                    await check.SayAsync(bitJson, givenStatus, cancellationToken);
                    cli.Console.Fail("bit.json is left as it was.");
                    return CliApp.ExitFailed;
                }

                if (bitJson.ProjectId is null)
                {
                    GiveId(givenStatus.License!.Project, given);
                }
                else
                {
                    bitJson.SetLicense(given);
                }

                check.SaySaved(cli.Console.Out, givenStatus.License!);
                await check.SayAsync(bitJson, givenStatus, cancellationToken);

                return CliApp.ExitOk;
            }

            var status = await check.EvaluateAsync(bitJson, bitJson.License, cancellationToken);

            if (status.Elsewhere is { } elsewhere)
            {
                var isNewApp = parseResult.GetValue(newAppOption);

                if (isNewApp is false && parseResult.GetValue(sameProjectOption) is false)
                {
                    if (cli.IsInteractive is false)
                        return cli.UsageError("needs-an-answer", "The license in bit.json is for another git repository. Run bit license --same-project if this is the same project in a new repository, or bit license --new-app if it's a new app, which gets an id of its own.");

                    isNewApp = cli.Prompter.Select("The license in bit.json is for another git repository. Is this the same project in a new repository, or a new app?", [false, true], false, isNew => isNew ? "A new app, with an id of its own" : "The same project");
                }

                if (isNewApp)
                {
                    GiveId(Guid.NewGuid());
                    status = await check.EvaluateAsync(bitJson, bitJson.License, cancellationToken);
                }
                else
                {
                    if (bitJson.ProjectId is null)
                    {
                        GiveId(elsewhere.Project, bitJson.License);
                    }

                    status = new(null, true, [new("A license names its repository's first commit.", LicenseCheck.GetANewOne)]);
                }
            }
            else if (bitJson.ProjectId is null && status.License is { } own)
            {
                GiveId(own.Project, bitJson.License);
            }
            // Not when git or this computer's date is in the way: the license may still give the project its id.
            else if (bitJson.ProjectId is null && status.Lines[^1].Link is not null)
            {
                GiveId(Guid.NewGuid());
                status = await check.EvaluateAsync(bitJson, bitJson.License, cancellationToken);
            }

            if (bitJson is { ProjectId: not null, License: null } && (await check.FirstCommitAsync(bitJson.Directory, cancellationToken)).Commit is not null)
            {
                var steps = new ProjectSteps(cli, ProjectContext.At(bitJson.Directory, bitJson.Name));
                var trial = await cli.Console.RunWithStatusAsync("Getting a trial license", progress => steps.TrialLicenseAsync(progress, cancellationToken));

                bitJson = BitJsonFile.Read(bitJson.FilePath) ?? bitJson;
                status = trial.Status is StepStatus.Succeeded
                    ? await check.EvaluateAsync(bitJson, bitJson.License, cancellationToken)
                    : new(null, true, [trial.Hint is { } refusal ? new(refusal, "Or get this project's license") : new("bit Fabric gave no trial.", "Run bit license again later, or get its license")]);

                if (status.License is not null)
                {
                    check.SaySaved(cli.Console.Out);
                }
            }

            cli.Console.Out.MarkupLine($"[bold]{Markup.Escape(bitJson.Name)}[/] [grey]{bitJson.ProjectId:D}[/]");

            if (status.License is { } license)
            {
                var anyTime = status.Lines.Any(line => line.Link is not null) ? null : license.IsTrial ? "Get its license any time" : "Renew it any time";
                cli.Console.UnwrappedLine((await check.CompleteAsync(bitJson, status, new(check.Describe(license), anyTime), waits: false, cancellationToken)).Text);
            }

            return await check.SayAndWaitAsync(bitJson, status, cancellationToken) ? CliApp.ExitOk : CliApp.ExitFailed;

            void GiveId(Guid id, string? document = null)
            {
                NewProjectIdentity.Give(bitJson, id, document);
                cli.Console.Out.MarkupLine($"[green]{cli.Console.OkSymbol}[/] Set the project's id in bit.json and the AI tools' MCP settings. Commit them.");
            }
        });

        return command;
    }
}
