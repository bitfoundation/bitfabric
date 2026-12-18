using System.Diagnostics;
using System.IO.Compression;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;

namespace Bit.Cli.Tests;

[TestClass]
public class DiffTests
{
    [TestMethod]
    public void BitJson_Should_GiveTheVersionNameAndOptions()
    {
        using var host = new Infrastructure.TestHost();
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "bit.json"), """
            {
                "template": "bit-bp",
                "version": "10.8.0",
                "name": "Contoso",
                "options": { "database": "PostgreSQL", "aspire": "False", "sample": true, "url": 5 }
            }
            """);

        var record = TemplateDiff.ReadProject(host.WorkingDirectory);

        Assert.AreEqual("10.8.0", record.Version);
        Assert.AreEqual("Contoso", record.Name);
        CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["database"] = "PostgreSQL", ["aspire"] = "False", ["sample"] = "true" }, record.Options.ToDictionary());

        var (arguments, _) = TemplateDiff.TemplateArguments(TemplateManifest.Embedded, record.Options);
        CollectionAssert.AreEqual(new[] { "--database", "PostgreSQL", "--aspire", "false", "--sample", "true" }, arguments);

        File.Delete(Path.Combine(host.WorkingDirectory, "bit.json"));
        Assert.IsNull(TemplateDiff.ReadProject(host.WorkingDirectory).Version);
    }

    [TestMethod]
    public void AProjectFromBeforeTheFrameworkOption_Should_KeepItsOwnFramework()
    {
        using var host = new Infrastructure.TestHost();
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "bit.json"), """{ "version": "11.0.0-pre-09", "name": "Contoso", "options": { "database": "PostgreSQL" } }""");
        var core = Path.Combine(host.WorkingDirectory, "src", "Client", "Contoso.Client.Core");
        Directory.CreateDirectory(core);
        File.WriteAllText(Path.Combine(core, "Contoso.Client.Core.csproj"), "<Project><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");

        Assert.AreEqual("net11.0", TemplateDiff.ReadProject(host.WorkingDirectory).Options["framework"]);

        File.Delete(Path.Combine(host.WorkingDirectory, "bit.json"));
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "Contoso.slnx"), "<Solution />");

        Assert.AreEqual("net11.0", TemplateDiff.ReadProject(host.WorkingDirectory).Options["framework"]);
    }

    [TestMethod]
    public void TheSummary_Should_ShowThePasswordTheReadmeNames()
    {
        Assert.AreEqual("40817263", NewWorkflow.ReadSeedPassword("pre-confirmed accounts whose password is **`40817263`**:"));
        Assert.IsNull(NewWorkflow.ReadSeedPassword("## Welcome!"));
    }

    [TestMethod]
    public void EachVersion_Should_GetOnlyTheOptionsItHas()
    {
        var options = new Dictionary<string, string> { ["database"] = "postgresql", ["madeUp"] = "true", ["module"] = "Nope" };

        var (arguments, unknown) = TemplateDiff.TemplateArguments(TemplateManifest.Embedded, options);

        CollectionAssert.AreEqual(new[] { "--database", "PostgreSQL" }, arguments);
        CollectionAssert.AreEquivalent(new[] { "--madeUp true", "--module Nope" }, unknown);
    }

    [TestMethod]
    public async Task TheDiff_Should_GoToAFolderOfTheUsersOwn()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);

        await host.RunAsync("diff", "10.6.0", "10.7.0", "--name", "Shop");

        Assert.AreEqual(Path.Combine(host.Environment.BitDirectory, "diff", "Shop-10.6.0-10.7.0"), host.Runner.Calls.First(c => c.FileName is "git").WorkingDirectory, "Others can plant a link in the shared temp folder.");
    }

    [TestMethod]
    public async Task ANameThatIsAPath_Should_BeRefusedBeforeItCreatesAnything()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "bit.json"), """{ "version": "10.6.0", "name": "../../Shop" }""");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("diff", "10.6.0", "10.7.0"), host.Output);
        StringAssert.Contains(host.FlatOutput, "isn't a project name");
        Assert.IsEmpty(host.Runner.Calls);
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Environment.BitDirectory, "diff")));
    }

    [TestMethod]
    public async Task AnOptionDiffDoesntHave_Should_StopBeforeItCreatesAnything()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("diff", "--yes", "--name", "Shop"), host.Output);
        StringAssert.Contains(host.FlatOutput, "'--yes' isn't a bit Boilerplate version");
        Assert.IsEmpty(host.Runner.Calls);
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Environment.BitDirectory, "diff")));
    }

    [TestMethod]
    public async Task AnOptionDiffDoesntHave_Should_BeNamedAfterABareYesNoOption()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("diff", "10.6.0", "10.7.0", "--name", "Shop", "--aspire", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "bit diff has no --yes option.");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task AFrameworkChange_Should_StartFromTheProjectsOwnFramework()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "bit.json"), """{ "version": "11.0.0-pre-14", "name": "Contoso", "options": { "framework": "net10.0" } }""");

        await host.RunAsync("diff", "--framework", "net11.0");

        StringAssert.Contains(host.FlatOutput, "from net10.0 to net11.0");
    }

    [TestMethod]
    public async Task ALocalTemplate_Should_GoByTheVersionItsBitJsonRecords()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);
        ComparesWith(host, "10.6.0", EmbeddedTemplateJson());

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("diff", "10.6.0", "--name", "Shop", "--template-package", LocalTemplate(host, "10.9.0-pre-01")), host.Output);

        Assert.AreEqual(Path.Combine(host.Environment.BitDirectory, "diff", "Shop-10.6.0-10.9.0-pre-01-local"), host.Runner.Calls.First(c => c.FileName is "git").WorkingDirectory);
        Assert.IsTrue(host.Runner.Calls.Any(c => c.Arguments.Contains("bit Boilerplate 10.9.0-pre-01 (local)")), "The second commit names the version.");
        StringAssert.Contains(host.FlatOutput, "bit Boilerplate 10.6.0 → 10.9.0-pre-01 (local)");
    }

    [TestMethod]
    public async Task ALocalTemplateWhoseBitJsonHoldsNoVersion_Should_StayInsideTheDiffFolder()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);
        ComparesWith(host, "10.6.0", EmbeddedTemplateJson());

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("diff", "10.6.0", "--name", "Shop", "--template-package", LocalTemplate(host, "x/../../victim")), host.Output);

        Assert.AreEqual(Path.Combine(host.Environment.BitDirectory, "diff", "Shop-10.6.0-local"), host.Runner.Calls.First(c => c.FileName is "git").WorkingDirectory);
    }

    [TestMethod]
    public async Task AnOptionTheOlderVersionLacks_Should_BeNamedWhereTheSummarySaysWhatDiffers()
    {
        using var host = new Infrastructure.TestHost(HostOs.Linux);
        ComparesWith(host, "10.6.0", """{ "symbols": { "database": { "type": "parameter", "datatype": "choice", "defaultValue": "Sqlite", "choices": [{ "choice": "Sqlite" }] } } }""");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("diff", "10.6.0", "--name", "Shop", "--template-package", LocalTemplate(host, "10.9.0-pre-01"), "--theme", "Glass"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Both have the same name and options, apart from --theme Glass, which bit Boilerplate 10.6.0 doesn't have.");
    }

    [TestMethod]
    public void FolderRemover_Should_RemoveALinkedFolderButNotWhatItLinksTo()
    {
        using var host = new Infrastructure.TestHost();
        var target = Directory.CreateDirectory(Path.Combine(host.Root, "projects")).FullName;
        File.WriteAllText(Path.Combine(target, "Program.cs"), "keep");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(target, "src")).FullName, "App.cs"), "keep");
        var link = Path.Combine(Directory.CreateDirectory(Path.Combine(host.Root, "bit-diff")).FullName, "Shop-10.6.0-10.7.0");
        Link(link, target);

        var (failures, _) = FolderRemover.Delete(link);

        Assert.IsEmpty(failures);
        Assert.IsFalse(Path.Exists(link));
        Assert.IsTrue(File.Exists(Path.Combine(target, "Program.cs")));
        Assert.IsTrue(File.Exists(Path.Combine(target, "src", "App.cs")));
    }

    /// <summary>The template's folder in a bitfabric checkout, whose bit.json records <paramref name="version"/>.</summary>
    private static string LocalTemplate(Infrastructure.TestHost host, string version)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.Root, "src", "Boilerplate", "Bit.Boilerplate")).FullName;
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, ".template.config")).FullName, "template.json"), EmbeddedTemplateJson());
        File.WriteAllText(Path.Combine(folder, "bit.json"), $$"""{ "template": "bit-bp", "version": "{{version}}", "name": "Boilerplate" }""");

        return folder;
    }

    /// <summary>bit Boilerplate <paramref name="version"/> installs with <paramref name="templateJson"/>, and git init makes the folder bit diff writes to.</summary>
    private static void ComparesWith(Infrastructure.TestHost host, string version, string templateJson)
    {
        host.Runner.On("dotnet", $"new install Bit.Boilerplate@{version}", spec =>
        {
            var arguments = spec.Arguments.ToList();
            var packages = Directory.CreateDirectory(Path.Combine(arguments[arguments.IndexOf("--debug:custom-hive") + 1], "packages")).FullName;
            using var archive = ZipFile.Open(Path.Combine(packages, $"Bit.Boilerplate.{version}.nupkg"), ZipArchiveMode.Create);

            using (var nuspec = new StreamWriter(archive.CreateEntry("Bit.Boilerplate.nuspec").Open()))
            {
                nuspec.Write($"<package><metadata><id>Bit.Boilerplate</id><version>{version}</version></metadata></package>");
            }

            using (var template = new StreamWriter(archive.CreateEntry("content/Bit.Boilerplate/.template.config/template.json").Open()))
            {
                template.Write(templateJson);
            }

            return new ProcessResult { ExitCode = 0 };
        });

        host.Runner.On("git", "init", spec =>
        {
            Directory.CreateDirectory(Path.Combine(spec.WorkingDirectory!, ".git", "info"));
            return new ProcessResult { ExitCode = 0 };
        });
    }

    private static string EmbeddedTemplateJson()
    {
        using var reader = new StreamReader(typeof(CliApp).Assembly.GetManifestResourceStream("Bit.Cli.template.json")!);
        return reader.ReadToEnd();
    }

    private static void Link(string link, string target)
    {
        if (OperatingSystem.IsWindows() is false)
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var junction = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true, UseShellExecute = false })!;
        junction.WaitForExit();
        Assert.AreEqual(0, junction.ExitCode);
    }
}
