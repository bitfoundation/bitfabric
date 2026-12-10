using System.CommandLine;
using System.Globalization;
using System.Text;
using Bit.Cli.Extension;

namespace Bit.Cli.Commands;

public static class ExtensionCommand
{
    public const string Name = "extension";

    public static Command Create(Func<CliServices> services)
    {
        var serveProject = new Option<string?>(ProjectOptions.ProjectName) { Description = "The folder the VS Code window has open. Default: the current folder.", HelpName = "folder" };
        var hostOption = new Option<int?>("--host-pid") { Description = "The VS Code extension host's process: the pages stop when it ends.", HelpName = "pid" };
        var languageOption = new Option<string?>("--language") { Description = "VS Code's display language, such as fa or zh-cn. The pages show in it when bit has it and the user picked none.", HelpName = "language" };
        var frameOption = new Option<string?>("--frame-ancestor") { Description = "A page on this computer that may frame the pages besides VS Code, such as the Workbench that shows them: its origin, like http://localhost:6198.", HelpName = "origin", Hidden = true };

        var serve = new Command("serve", "Serve the pages of bit's VS Code extension, on this computer only, for one VS Code window. The extension starts it; its first line is the pages' address.")
        {
            serveProject,
            hostOption,
            languageOption,
            frameOption
        };

        serve.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var folder = Path.GetFullPath(parseResult.GetValue(serveProject) ?? ".", cli.Environment.CurrentDirectory);

            if (Directory.Exists(folder) is false)
                return cli.UsageError("folder-missing", $"{folder} doesn't exist.");

            var frameAncestor = parseResult.GetValue(frameOption);

            if (frameAncestor is not null && ExtensionServer.IsLocalOrigin(frameAncestor) is false)
                return cli.UsageError("frame-ancestor", $"{frameAncestor} isn't the origin of a page on this computer, like http://localhost:6198.");

            var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));

            ExtensionLanguage.Apply(ExtensionLanguage.Resolve(ExtensionLanguage.Picked(cli.Environment), parseResult.GetValue(languageOption), CultureInfo.InstalledUICulture));

            return await ExtensionServer.RunAsync(cli, folder, parseResult.GetValue(hostOption), input, output, cancellationToken, frameAncestor);
        });

        var installProject = new Option<string?>(ProjectOptions.ProjectName) { Description = "The project whose recommended extensions to install too. Default: the current folder.", HelpName = "folder" };

        var install = new Command("install", "Install bit's VS Code extension into VS Code, with the extensions the project recommends, Claude Code and Codex among them.")
        {
            installProject
        };

        install.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var folder = Path.GetFullPath(parseResult.GetValue(installProject) ?? ".", cli.Environment.CurrentDirectory);
            var directory = Projects.ProjectContext.FindProjectDirectory(folder) ?? folder;
            var project = Projects.ProjectContext.At(directory, Projects.ProjectContext.FindProjectName(directory) ?? Path.GetFileName(directory));
            var result = await new Projects.ProjectSteps(cli, project).VsCodeExtensionsAsync(line => cli.Log.Write(line), cancellationToken);

            cli.Console.Step(result.Status, result.Title, result.Detail);
            return result.Status is Infrastructure.StepStatus.Failed ? CliApp.ExitFailed : CliApp.ExitOk;
        });

        return new Command(Name, "bit's VS Code extension: install it into VS Code, or serve its pages for it.")
        {
            serve,
            install
        };
    }
}
