using System.Text;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>A command as the page shows it: what it does for the visitor, in plain words, and the command itself.</summary>
public sealed record AppCliCommand(string Command, string Title, string Text);

/// <summary>A stage of a project's life, the commands that serve it, and what it is.</summary>
public sealed record AppCliStage(string Icon, string Title, string Text, AppCliCommand[] Commands);

/// <summary>A row of the list of every command: the command as <c>bit --help</c> names it, and one line on what it does.</summary>
public sealed record AppCliReference(string Command, string Text);

/// <summary>A way to install bit CLI: where, what it does, and the line to paste.</summary>
public sealed record AppCliInstall(string Icon, string Title, string Text, string Line);

/// <summary>One turn of the conversation the hero shows: what the visitor asks, the command their AI runs, and its answer.</summary>
public sealed record AppCliTurn(string Ask, string Command, string Reply);

/// <summary>A question <c>/cli</c> answers.</summary>
public sealed record AppCliQuestion(string Question, string Answer);

/// <summary>
/// What <c>/cli</c> says, written once: <see cref="CliPage"/> renders it, and <c>/cli.txt</c> writes the same as Markdown for AI
/// agents (See <see cref="Markdown"/>), so the two can't say different things. bit CLI is the tool every bit Fabric project is
/// made and kept with, and the visitor's AI agent usually runs it for them. Every command and what it does is from bit CLI's
/// own source and guide (src/Cli in this repository): the page never names a command or an option it doesn't have.
/// </summary>
public static class AppCliGuide
{
    /// <summary>The page as Markdown, which Server.Web serves.</summary>
    public const string MarkdownUrl = "/cli.txt";

    /// <summary>The package on nuget.org.</summary>
    public const string PackageUrl = "https://www.nuget.org/packages/Bit.Cli";

    /// <summary>bit CLI's source, in bit Fabric's own repository.</summary>
    public const string SourceUrl = "https://github.com/bitfoundation/bitfabric/tree/main/src/Cli";

    /// <summary>bit CLI's own guide to every command and option.</summary>
    public const string GuideUrl = "https://github.com/bitfoundation/bitfabric/blob/main/src/Cli/README.md";

    /// <summary>The license the source is under, and where it is.</summary>
    public const string License = "FCL-1.0-MIT";

    public const string LicenseUrl = "https://github.com/bitfoundation/bitfabric/blob/main/LICENSE.md";

    /// <summary>The line that verifies a build's attestation, as <c>bit about</c> prints it for the build it runs.</summary>
    public const string AttestationLine = "gh attestation verify <bit.dll> --repo bitfoundation/bitfabric";

    /// <summary>What lists every command.</summary>
    public const string HelpLine = "bit --help";

    /// <summary>The command that turns the error reports off.</summary>
    public const string TelemetryOffLine = "bit telemetry off";

    /// <summary>The installer the one line runs, without a project to create: it installs the SDK and bit CLI for the user.</summary>
    public static string WindowsInstallLine => $"powershell -c \"irm {NewProjectAnswers.InstallerHost}/install.ps1 -TimeoutSec {NewProjectAnswers.InstallerTimeoutSeconds} | iex\"";

    public static string UnixInstallLine => $"curl -fsSL --max-time {NewProjectAnswers.InstallerTimeoutSeconds} {NewProjectAnswers.InstallerHost}/install.sh | bash";

    /// <summary>The hero's conversation: the visitor asks in their own words, and their AI runs bit CLI.</summary>
    public static AppCliTurn[] Conversation(IStringLocalizer<LandingStrings> l) =>
    [
        new(l[nameof(LandingStrings.CliChatSetupAsk)], "bit setup https://github.com/you/your-app", l[nameof(LandingStrings.CliChatSetupReply)]),
        new(l[nameof(LandingStrings.CliChatRatingAsk)], "bit migration add AddProductRating", l[nameof(LandingStrings.CliChatRatingReply)])
    ];

    /// <summary>What it does for the visitor, by the stage of the project it serves.</summary>
    public static AppCliStage[] Stages(IStringLocalizer<LandingStrings> l) =>
    [
        new(BitIconName.Rocket, l[nameof(LandingStrings.CliStageStart)], l[nameof(LandingStrings.CliStageStartText)],
        [
            new("bit new", l[nameof(LandingStrings.CliNewTitle)], l[nameof(LandingStrings.CliNewText)]),
            new("bit setup", l[nameof(LandingStrings.CliSetupTitle)], l[nameof(LandingStrings.CliSetupText)]),
            new("bit run", l[nameof(LandingStrings.CliRunTitle)], l[nameof(LandingStrings.CliRunText)])
        ]),
        new(BitIconName.CloudUpload, l[nameof(LandingStrings.CliStageLive)], l[nameof(LandingStrings.CliStageLiveText)],
        [
            new("bit keys", l[nameof(LandingStrings.CliKeysTitle)], l[nameof(LandingStrings.CliKeysText)]),
            new("bit pipeline", l[nameof(LandingStrings.CliPipelineTitle)], l[nameof(LandingStrings.CliPipelineText)]),
            new("bit api check", l[nameof(LandingStrings.CliApiTitle)], l[nameof(LandingStrings.CliApiText)])
        ]),
        new(BitIconName.Sync, l[nameof(LandingStrings.CliStageGrow)], l[nameof(LandingStrings.CliStageGrowText)],
        [
            new("bit migration add", l[nameof(LandingStrings.CliMigrationTitle)], l[nameof(LandingStrings.CliMigrationText)]),
            new("bit translate", l[nameof(LandingStrings.CliTranslateTitle)], l[nameof(LandingStrings.CliTranslateText)]),
            new("bit diff", l[nameof(LandingStrings.CliDiffTitle)], l[nameof(LandingStrings.CliDiffText)])
        ])
    ];

    /// <summary>Why the visitor rarely types any of it: their AI knows when to run each command, what to do when one stops, and bit CLI keeps itself current.</summary>
    public static AppHomeTile[] YourAI(IStringLocalizer<LandingStrings> l) =>
    [
        new(BitIconName.Robot, l[nameof(LandingStrings.CliKnowsWhen)], l[nameof(LandingStrings.CliKnowsWhenText)]),
        new(BitIconName.Lifesaver, l[nameof(LandingStrings.CliStuckStep)], l[nameof(LandingStrings.CliStuckStepText)]),
        new(BitIconName.SyncStatus, l[nameof(LandingStrings.CliRightVersion)], l[nameof(LandingStrings.CliRightVersionText)])
    ];

    /// <summary>Every command <c>bit --help</c> lists, in its order, one line each.</summary>
    public static AppCliReference[] Commands(IStringLocalizer<LandingStrings> l) =>
    [
        new("bit new", l[nameof(LandingStrings.CliRefNew)]),
        new("bit setup", l[nameof(LandingStrings.CliRefSetup)]),
        new("bit run", l[nameof(LandingStrings.CliRefRun)]),
        new("bit share", l[nameof(LandingStrings.CliRefShare)]),
        new("bit codespace", l[nameof(LandingStrings.CliRefCodespace)]),
        new("bit diff", l[nameof(LandingStrings.CliRefDiff)]),
        new("bit doctor", l[nameof(LandingStrings.CliRefDoctor)]),
        new("bit trust", l[nameof(LandingStrings.CliRefTrust)]),
        new("bit clean", l[nameof(LandingStrings.CliRefClean)]),
        new("bit rename", l[nameof(LandingStrings.CliRefRename)]),
        new("bit copy", l[nameof(LandingStrings.CliRefCopy)]),
        new("bit remove", l[nameof(LandingStrings.CliRefRemove)]),
        new("bit worktree", l[nameof(LandingStrings.CliRefWorktree)]),
        new("bit migration", l[nameof(LandingStrings.CliRefMigration)]),
        new("bit api", l[nameof(LandingStrings.CliRefApi)]),
        new("bit check", l[nameof(LandingStrings.CliRefCheck)]),
        new("bit hook", l[nameof(LandingStrings.CliRefHook)]),
        new("bit db", l[nameof(LandingStrings.CliRefDb)]),
        new("bit outdated", l[nameof(LandingStrings.CliRefOutdated)]),
        new("bit translate", l[nameof(LandingStrings.CliRefTranslate)]),
        new("bit decode", l[nameof(LandingStrings.CliRefDecode)]),
        new("bit keys", l[nameof(LandingStrings.CliRefKeys)]),
        new("bit pipeline", l[nameof(LandingStrings.CliRefPipeline)]),
        new("bit aot-profile", l[nameof(LandingStrings.CliRefAotProfile)]),
        new("bit extension", l[nameof(LandingStrings.CliRefExtension)]),
        new("bit telemetry", l[nameof(LandingStrings.CliRefTelemetry)]),
        new("bit update", l[nameof(LandingStrings.CliRefUpdate)]),
        new("bit license", l[nameof(LandingStrings.CliRefLicense)]),
        new("bit about", l[nameof(LandingStrings.CliRefAbout)])
    ];

    /// <summary>
    /// The ways to install it on its own: the one line's installers, or the package with the SDK already there, at
    /// <paramref name="version"/> (See IBitCliInstallVersion).
    /// </summary>
    public static AppCliInstall[] Installs(IStringLocalizer<LandingStrings> l, string? version = null) =>
    [
        new(BitIconName.WindowsLogo, l[nameof(LandingStrings.NewProjectWindows)], l[nameof(LandingStrings.CliInstallWindowsText)], WindowsInstallLine),
        new(BitIconName.CommandPrompt, l[nameof(LandingStrings.CliInstallUnix)], l[nameof(LandingStrings.CliInstallUnixText)], UnixInstallLine),
        new(BitIconName.Package, l[nameof(LandingStrings.CliInstallSdk)], l[nameof(LandingStrings.CliInstallSdkText)], NewProjectAnswers.ManualInstallLine(version))
    ];

    /// <summary>What the visitor can check for themselves: the source, the build and what it reports.</summary>
    public static AppHomeTile[] Check(IStringLocalizer<LandingStrings> l, RenderFragment? source = null, RenderFragment? verify = null, RenderFragment? telemetry = null) =>
    [
        new(BitIconName.Code, l[nameof(LandingStrings.CliCheckSource)], l[nameof(LandingStrings.CliCheckSourceText), License], More: source),
        new(BitIconName.Certificate, l[nameof(LandingStrings.CliCheckBuild)], l[nameof(LandingStrings.CliCheckBuildText)], More: verify),
        new(BitIconName.View, l[nameof(LandingStrings.CliCheckReports)], l[nameof(LandingStrings.CliCheckReportsText)], More: telemetry)
    ];

    public static AppCliQuestion[] Questions(IStringLocalizer<LandingStrings> l) =>
    [
        new(l[nameof(LandingStrings.CliQuestionLearn)], l[nameof(LandingStrings.CliAnswerLearn)]),
        new(l[nameof(LandingStrings.CliQuestionComputers)], l[nameof(LandingStrings.CliAnswerComputers)]),
        new(l[nameof(LandingStrings.CliQuestionChanges)], l[nameof(LandingStrings.CliAnswerChanges)]),
        new(l[nameof(LandingStrings.CliQuestionBitPlatform)], l[nameof(LandingStrings.CliAnswerBitPlatform)])
    ];

    /// <summary>
    /// The page as Markdown for AI agents, in the order the page shows it. <paramref name="pageUrl"/> and
    /// <paramref name="getStartedUrl"/> are whole addresses on the host serving it.
    /// </summary>
    public static string Markdown(IStringLocalizer<LandingStrings> l, string pageUrl, string getStartedUrl, string? installVersion = null)
    {
        var md = new StringBuilder();

        md.Append("# ").AppendLine(l[nameof(LandingStrings.CliTitle)]).AppendLine();
        md.AppendLine(l[nameof(LandingStrings.CliLead)]).AppendLine();
        md.Append("The page: ").AppendLine(pageUrl).AppendLine();

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CliWhatTitle)]).AppendLine();
        foreach (var stage in Stages(l))
        {
            md.Append("### ").AppendLine(stage.Title).AppendLine();
            md.AppendLine(stage.Text).AppendLine();
            foreach (var command in stage.Commands)
            {
                md.Append("- **").Append(command.Title).Append("** (`").Append(command.Command).Append("`): ").AppendLine(command.Text);
            }
            md.AppendLine();
        }

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CliYourAITitle)]).AppendLine();
        foreach (var turn in Conversation(l))
        {
            md.Append("- ").Append(turn.Ask).Append(" → `").Append(turn.Command).Append("`: ").AppendLine(turn.Reply);
        }
        md.AppendLine();
        foreach (var tile in YourAI(l))
        {
            md.Append("- **").Append(tile.Title).Append("**: ").AppendLine(tile.Text);
        }
        md.AppendLine();

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CliCommandsTitle)]).AppendLine();
        md.AppendLine(l[nameof(LandingStrings.CliCommandsIntro), HelpLine, "bit <command> --help"]).AppendLine();
        md.Append("| ").Append(l[nameof(LandingStrings.CliCommandColumn)]).Append(" | ").Append(l[nameof(LandingStrings.NewProjectStepWhatItDoes)]).AppendLine(" |");
        md.AppendLine("|---|---|");
        foreach (var command in Commands(l))
        {
            md.Append("| `").Append(command.Command).Append("` | ").Append(command.Text).AppendLine(" |");
        }
        md.AppendLine();
        md.Append('[').Append(l[nameof(LandingStrings.CliGuideLink)]).Append("](").Append(GuideUrl).AppendLine(")").AppendLine();

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CliInstallTitle)]).AppendLine();
        md.AppendLine(l[nameof(LandingStrings.CliInstallIntro)]).AppendLine();
        foreach (var install in Installs(l, installVersion))
        {
            md.Append("### ").AppendLine(install.Title).AppendLine();
            md.AppendLine(install.Text).AppendLine();
            md.AppendLine("```").AppendLine(install.Line).AppendLine("```").AppendLine();
        }
        md.Append("- [").Append(l[nameof(LandingStrings.CliPackageLink)]).Append("](").Append(PackageUrl).AppendLine(")");
        md.Append("- [").Append(l[nameof(LandingStrings.CliSourceLink)]).Append("](").Append(SourceUrl).AppendLine(")");
        md.AppendLine();

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CliCheckTitle)]).AppendLine();
        foreach (var tile in Check(l))
        {
            md.Append("- **").Append(tile.Title).Append("**: ").AppendLine(tile.Text);
        }
        md.AppendLine();
        md.AppendLine("```").AppendLine(AttestationLine).AppendLine(TelemetryOffLine).AppendLine("```").AppendLine();
        md.Append('[').Append(License).Append("](").Append(LicenseUrl).AppendLine(")").AppendLine();

        md.Append("## ").AppendLine(l[nameof(LandingStrings.CompareQuestionsTitle)]).AppendLine();
        foreach (var question in Questions(l))
        {
            md.Append("### ").AppendLine(question.Question).AppendLine();
            md.AppendLine(question.Answer).AppendLine();
        }

        md.Append("## ").AppendLine(l[nameof(LandingStrings.AppHomeFinalTitle)]).AppendLine();
        md.AppendLine(l[nameof(LandingStrings.AppHomeFinalText)]).AppendLine();
        md.Append('[').Append(l[nameof(LandingStrings.AppHomeGetStarted)]).Append("](").Append(getStartedUrl).AppendLine(")");

        return md.ToString().ReplaceLineEndings("\n");
    }
}
