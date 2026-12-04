using System.Diagnostics;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class CleanTests
{
    [TestMethod]
    public async Task Clean_Should_DeleteOnlyTheBuildOutputsGitIgnores()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = CreateProject(host);
        var app = Path.Combine(folder, "src", "Contoso.Client");

        Write(folder, ".gitignore", "[Bb]in/\n[Oo]bj/\nnode_modules/\nartifacts/\n*.user\n*.map\n/**/*.css\n/src/Contoso.Client/wwwroot/scripts/app*.js\n.env\n");
        Write(app, "wwwroot/service-worker.js", "self.addEventListener('fetch', () => {});");
        Write(app, "wwwroot/styles/brand.css", ":root { --brand: teal; }");
        Write(app, "Components/HomePage.razor.scss", ".home { color: teal; }");
        await GitAsync(folder, "init", "-b", "main");
        await GitAsync(folder, "add", ".");
        await GitAsync(folder, "add", "-f", "src/Contoso.Client/wwwroot/styles/brand.css");
        await GitAsync(folder, "commit", "-m", "First");

        Write(app, "bin/Debug/Contoso.Client.dll", new string('x', 2048));
        Write(app, "obj/project.assets.json", "{}");
        Write(app, "node_modules/sass/sass.js", "");
        Write(folder, "artifacts/workbench/Contoso.Workbench.dll", "");
        Write(app, "Contoso.Client.csproj.user", "<Project />");
        Write(app, "Components/HomePage.razor.css", ".home { color: teal; }");
        Write(app, "Components/HomePage.razor.css.map", "{}");
        Write(app, "wwwroot/scripts/app.js", "");
        Write(app, "wwwroot/scripts/app.js.map", "{}");
        Write(app, "Scripts/push.js", "export {};");
        Write(folder, ".env", "OpenAI__ApiKey=local");
        Directory.CreateDirectory(Path.Combine(folder, "src", "Contoso.Client", "Features"));
        Write(folder, ".claude/worktrees/cart/.git", "gitdir: ../../../.git/worktrees/cart");
        Write(folder, ".claude/worktrees/cart/src/Contoso.Client/bin/Contoso.Client.dll", "");
        Write(folder, ".claude/worktrees/cart/src/Contoso.Client/wwwroot/service-worker.js", "");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);

        foreach (var gone in new[] { "bin", "obj", "node_modules", "Contoso.Client.csproj.user", "Components/HomePage.razor.css", "Components/HomePage.razor.css.map", "wwwroot/scripts" })
        {
            Assert.IsFalse(Path.Exists(Path.Combine(app, gone)), $"{gone} is still there.");
        }

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "artifacts")));

        foreach (var kept in new[] { "src/Contoso.Client/wwwroot/service-worker.js", "src/Contoso.Client/wwwroot/styles/brand.css", "src/Contoso.Client/Components/HomePage.razor.scss", "src/Contoso.Client/Scripts/push.js", ".env", "src/Contoso.Client/Features", ".git", ".claude/worktrees/cart/src/Contoso.Client/bin", ".claude/worktrees/cart/src/Contoso.Client/wwwroot/service-worker.js" })
        {
            Assert.IsTrue(Path.Exists(Path.Combine(folder, kept)), $"{kept} was deleted.");
        }

        StringAssert.Contains(host.FlatOutput, "Deleted the build outputs 4 folders and 5 files, 2 KB");
    }

    [TestMethod]
    public async Task Clean_Should_DeleteOnlyTheBuildFoldersWhereGitCantTellTheFilesApart()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        Write(folder, "src/Contoso.Client/obj/project.assets.json", "{}");
        Write(folder, "src/Contoso.Client/wwwroot/service-worker.js", "");
        host.Runner.On("git", "check-ignore", 128, "fatal: not a git repository (or any of the parent directories): .git");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Contoso.Client", "obj")));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Contoso.Client", "wwwroot", "service-worker.js")));
        StringAssert.Contains(host.FlatOutput, "Left the generated CSS and JavaScript files git can't tell them from the project's own here");
        StringAssert.Contains(host.FlatOutput, "not a git repository (or any of the parent directories): .git");
        Assert.IsTrue(host.Runner.Calls.All(call => call.FileName == "git"), "bit clean runs nothing but git: no dotnet clean, and no build server is stopped.");
    }

    [TestMethod]
    public async Task Clean_Should_NameWhatItCouldNotDelete()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        var obj = Path.Combine(folder, "src", "Contoso.Server.Api.With.A.Name.Long.Enough.To.Pass.The.Width.Of.A.Terminal", "obj");
        Write(obj, "project.assets.json", "{}");
        Write(folder, "src/Contoso.Client/bin/Contoso.Client.dll", "");
        host.Runner.On("git", "check-ignore", spec => new ProcessResult { ExitCode = 0, Output = spec.StandardInput ?? "" });

        using (File.Open(Path.Combine(obj, "project.assets.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("clean", folder));
        }

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Contoso.Client", "bin")));
        StringAssert.Contains(host.FlatOutput, "Couldn't delete some build outputs deleted 1 folder");
        StringAssert.Contains(host.FlatOutput, obj);
        StringAssert.Contains(host.FlatOutput, "Close the IDEs and apps that use the project, then run bit clean again.");
    }

    [TestMethod]
    public async Task Clean_Should_NeedAProjectFolder()
    {
        using var host = new TestHost(HostOs.Linux);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("clean", host.WorkingDirectory));
        StringAssert.Contains(host.Output, "isn't a bit Boilerplate project folder");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Clean_Should_StopAnAppThatRunsFromTheProjectFolder()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        var app = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "Server", "Contoso.Server.Api", "bin", "Debug")).FullName, "Contoso.Server.Api.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), app);

        using var process = Process.Start(new ProcessStartInfo(app) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(0, await host.RunAsync("clean", folder), host.Output);
            Assert.IsTrue(process.WaitForExit(TimeSpan.FromSeconds(10)));
            StringAssert.Contains(host.FlatOutput, $"Stopped Contoso.Server.Api process {process.Id}");
        }
        finally
        {
            if (process.HasExited is false)
            {
                process.Kill();
            }
        }
    }

    [TestMethod]
    public void IsUnder_Should_MatchOnlyPathsInsideTheFolder()
    {
        Assert.IsTrue(ProjectProcesses.IsUnder(@"C:\Projects\Shop\src\bin\Shop.exe", @"C:\Projects\Shop"));
        Assert.IsTrue(ProjectProcesses.IsUnder(@"c:\projects\shop\node_modules\sass-embedded\dart.exe", @"C:\Projects\Shop\"));
        Assert.IsTrue(ProjectProcesses.IsUnder("/home/me/Shop/bin/Shop", "/home/me/Shop/"));

        Assert.IsFalse(ProjectProcesses.IsUnder(@"C:\Projects\Shop2\bin\Shop.exe", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.IsUnder(@"C:\Projects\Shop.exe", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.IsUnder(@"C:\Projects\Shop", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.IsUnder(@"C:\Projects\Shop\", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.IsUnder(@"C:\Program Files\dotnet\dotnet.exe", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.IsUnder("/home/me/Shopping/bin/Shop", "/home/me/Shop"));
    }

    [TestMethod]
    public void Mentions_Should_MatchTheFolderAndPathsInsideIt()
    {
        Assert.IsTrue(ProjectProcesses.Mentions(@"""dotnet"" watch --project C:\Projects\Shop\src\Server\Shop.Server.AppHost\Shop.Server.AppHost.csproj --", @"C:\Projects\Shop"));
        Assert.IsTrue(ProjectProcesses.Mentions(@"aspire.exe run --apphost ""c:\projects\shop""", @"C:\Projects\Shop\"));
        Assert.IsTrue(ProjectProcesses.Mentions(@"dotnet build C:\Projects\Shop", @"C:\Projects\Shop"));
        Assert.IsTrue(ProjectProcesses.Mentions("dotnet run --project /home/me/Shop/src/Shop.csproj", "/home/me/Shop"));

        Assert.IsFalse(ProjectProcesses.Mentions(@"dotnet build C:\Projects\Shop2\Shop2.slnx", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.Mentions(@"dotnet build C:\Projects\Shop.slnx C:\Projects\Shopping", @"C:\Projects\Shop"));
        Assert.IsFalse(ProjectProcesses.Mentions("dotnet build-server shutdown", ""));
    }

    [TestMethod]
    public void Mentions_Should_ResolveRelativePathsAndKeepQuotedPathsWhole()
    {
        var projects = Path.Combine(Path.GetTempPath(), "Projects");
        var shop = Path.Combine(projects, "Shop");

        Assert.IsTrue(ProjectProcesses.Mentions($"dotnet watch --project {Path.Combine("Shop", "src", "Shop.Server.AppHost.csproj")}", shop, projects));
        Assert.IsTrue(ProjectProcesses.Mentions($"dotnet build {Path.Combine("..", "Shop", "Shop.slnx")}", shop, Path.Combine(projects, "Other")));
        Assert.IsTrue(ProjectProcesses.Mentions($"dotnet build -p:OutDir=\"{Path.Combine(shop, "bin")}\"", shop, projects));
        Assert.IsTrue(ProjectProcesses.Mentions("dotnet build Shop", shop, projects));

        Assert.IsFalse(ProjectProcesses.Mentions($"dotnet watch --project \"{Path.Combine(projects, "Shop New", "src", "Shop.Server.AppHost.csproj")}\"", shop, projects));
        Assert.IsFalse(ProjectProcesses.Mentions($"dotnet watch --project {Path.Combine("Shop", "src", "Shop.Server.AppHost.csproj")}", shop, Path.Combine(projects, "Other")));
        Assert.IsFalse(ProjectProcesses.Mentions("aspire ps --follow --format json", shop, projects));
    }

    private static string CreateProject(TestHost host)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        File.WriteAllText(Path.Combine(folder, "Contoso.slnx"), "<Solution />");
        return folder;
    }

    private static void Write(string folder, string relative, string text)
    {
        var path = Path.Combine(folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static async Task GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
    }
}
