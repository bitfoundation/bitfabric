using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /cli, the page about bit CLI, the tool every project is made and kept with: the commands it names, which a visitor or their
/// AI types, are bit CLI's own, read from its source in this repository.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>Every command the page names is one of bit CLI's, and its list has every command bit --help lists.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheCliPage_Should_NameOnlyCommandsBitCliHas_AndListEveryOneItHas()
    {
        var localizer = A.Fake<IStringLocalizer<LandingStrings>>();
        var commands = BitCliCommands();
        var listed = AppCliGuide.Commands(localizer).Select(command => command.Command).ToArray();

        foreach (var command in listed.Concat(AppCliGuide.Stages(localizer).SelectMany(stage => stage.Commands).Select(command => command.Command)).Concat(AppCliGuide.Conversation(localizer).Select(turn => turn.Command)))
        {
            var words = command.Split(' ');
            Assert.AreEqual("bit", words[0], $"\"{command}\" is a command of bit.");
            Assert.Contains(words[1], commands, $"bit CLI has the command \"{words[1]}\" the page names in \"{command}\".");
            if (words.Length > 2 && words[2].StartsWith("http", StringComparison.Ordinal) is false && char.IsLower(words[2][0]))
            {
                Assert.Contains(words[2], commands, $"bit CLI has the command \"{words[2]}\" the page names in \"{command}\".");
            }
        }
        foreach (var command in TopLevelBitCliCommands())
        {
            Assert.Contains($"bit {command}", listed, $"The list has bit {command}, which bit --help lists.");
        }
    }

    /// <summary>
    /// A page's words as a reader gets them: without its scripts and tags, its entities read and its white space one space, so a
    /// line to paste that the page sets word by word reads as the one line it is.
    /// </summary>
    private static string PlainText(string html) =>
        Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(WithoutScripts(html), "<[^>]+>", string.Empty)), @"\s+", " ");

    /// <summary>
    /// Every command and subcommand bit CLI declares, read from its source in this repository (src/Cli/Bit.Cli/Commands): by
    /// its name, or by the Name constant a command other code refers to declares it with.
    /// </summary>
    private static string[] BitCliCommands() =>
        [.. Directory.GetFiles(Path.Combine(BitCliSource(), "Commands"), "*.cs")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "new Command\\(\"(?<name>[a-z-]+)\"|const string Name = \"(?<name>[a-z-]+)\"").Select(match => match.Groups["name"].Value))
            .Distinct()];

    /// <summary>The commands bit's root command has, as CliApp registers them, without the one Windows' elevated process runs for bit itself.</summary>
    private static string[] TopLevelBitCliCommands() =>
        [.. Regex.Matches(File.ReadAllText(Path.Combine(BitCliSource(), "CliApp.cs")), "(?<name>\\w+)Command\\.Create\\(")
            .Select(match => match.Groups["name"].Value)
            .Where(name => name is not "AdminHelper")
            .Select(name => Regex.Replace(name, "(?<!^)([A-Z])", "-$1").ToLowerInvariant())];

    /// <summary>bit CLI's source folder, found from the tests' own folder up to the repository's root.</summary>
    private static string BitCliSource()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var source = Path.Combine(folder.FullName, "src", "Cli", "Bit.Cli");
            if (Directory.Exists(Path.Combine(source, "Commands")))
                return source;
        }

        throw new DirectoryNotFoundException("bit CLI's source (src/Cli/Bit.Cli) isn't in a folder above the tests.");
    }
}
