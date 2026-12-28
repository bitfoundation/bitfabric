using System.Diagnostics;
using System.Text;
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

        foreach (var gone in new[] { "bin", "obj", "node_modules", "Contoso.Client.csproj.user", "Components/HomePage.razor.css", "Components/HomePage.razor.css.map", "wwwroot/scripts", "Features" })
        {
            Assert.IsFalse(Path.Exists(Path.Combine(app, gone)), $"{gone} is still there.");
        }

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "artifacts")));

        foreach (var kept in new[] { "src/Contoso.Client/wwwroot/service-worker.js", "src/Contoso.Client/wwwroot/styles/brand.css", "src/Contoso.Client/Components/HomePage.razor.scss", "src/Contoso.Client/Scripts/push.js", ".env", ".git", ".claude/worktrees/cart/src/Contoso.Client/bin", ".claude/worktrees/cart/src/Contoso.Client/wwwroot/service-worker.js" })
        {
            Assert.IsTrue(Path.Exists(Path.Combine(folder, kept)), $"{kept} was deleted.");
        }
    }

    [TestMethod]
    public async Task Clean_Should_DeleteOnlyTheBuildFoldersWhereGitCantTellTheFilesApart()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        Write(folder, "src/Contoso.Client/Contoso.Client.csproj", "<Project />");
        Write(folder, "src/Contoso.Client/obj/project.assets.json", "{}");
        Write(folder, "src/Contoso.Client/wwwroot/service-worker.js", "");
        Write(folder, "tools/bin/backup.sh", "");
        Write(folder, "web/dist/index.html", "");
        host.Runner.On("git", "check-ignore", 128, "fatal: not a git repository (or any of the parent directories): .git");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Contoso.Client", "obj")));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Contoso.Client", "wwwroot", "service-worker.js")));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "tools", "bin", "backup.sh")), "A bin folder with no project beside it was deleted.");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "web", "dist", "index.html")));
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
        host.Runner.On("git", "check-ignore", spec => new ProcessResult { ExitCode = 0, Output = string.Join('\0', spec.StandardInput!.Split('\0').Where(path => path.EndsWith("/obj") || path.EndsWith("/bin"))) });

        using (File.Open(Path.Combine(obj, "project.assets.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("clean", folder));
        }

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Contoso.Client", "bin")));
        StringAssert.Contains(host.FlatOutput, obj);
    }

    [TestMethod]
    public async Task Clean_Should_CleanAnyRepository()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;

        Write(folder, ".gitignore", "node_modules/\ndist/\nout/\ntarget/\n__pycache__/\nbin/\n*.css\n*.local.js\n/scratch/\n/data/\n");
        Write(folder, "web/package.json", "{}");
        Write(folder, "build/release.sh", "");
        Write(folder, "apps/Contoso/Contoso.slnx", "<Solution />");
        await GitAsync(folder, "init", "-b", "main");
        await GitAsync(folder, "add", ".");
        await GitAsync(folder, "commit", "-m", "First");

        string[] gone = ["web/node_modules/react/index.js", "web/dist/index.html", "service/target/service.jar", "tools/__pycache__/seed.pyc", "build/tool/bin/tool.dll", "apps/Contoso/site.css", "scratch/app/node_modules/react/index.js"];
        string[] kept = ["web/config.local.js", "web/brand.css", "build/release.sh", "web/new-page.js", "scratch/dist/notes.txt", "scratch/app/package.json", "out/clone/.git", "out/clone/new.cs", "docs/dist/.git", "docs/dist/index.html"];

        foreach (var path in gone.Concat(kept))
        {
            Write(folder, path, "x");
        }

        Directory.CreateDirectory(Path.Combine(folder, "web", "empty", "deeper"));
        Directory.CreateDirectory(Path.Combine(folder, "libs", "theme"));
        Write(folder, "data/pg/PG_VERSION", "18");
        Directory.CreateDirectory(Path.Combine(folder, "data", "pg", "pg_notify"));
        await GitAsync(folder, "update-index", "--add", "--cacheinfo", "160000,1234567890123456789012345678901234567890,libs/theme");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);

        CollectionAssert.AreEqual(Array.Empty<string>(), gone.Append("web/empty").Append("service").Where(path => Path.Exists(Path.Combine(folder, path))).ToArray(), "Still there.");
        CollectionAssert.AreEqual(Array.Empty<string>(), kept.Append("libs/theme").Append("data/pg/pg_notify").Where(path => Path.Exists(Path.Combine(folder, path)) is false).ToArray(), "Deleted.");
    }

    [TestMethod]
    public async Task Clean_Should_DeleteNothingInARepositoryWhereGitDoesntAnswer()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        Write(folder, ".git/HEAD", "ref: refs/heads/main");
        Write(folder, "web/package.json", "{}");
        Write(folder, "web/node_modules/react/index.js", "");
        host.Runner.On("git", "check-ignore", 128, "");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("clean", folder), host.Output);

        Assert.IsTrue(File.Exists(Path.Combine(folder, "web", "node_modules", "react", "index.js")));
        StringAssert.Contains(host.FlatOutput, "git didn't answer");
        Assert.DoesNotContain("Found no build outputs", host.FlatOutput);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Clean_Should_LeaveTheHomeFolderAlone(bool withASolution)
    {
        using var host = new TestHost(HostOs.Linux);

        if (withASolution)
        {
            Write(host.Home, "Contoso.slnx", "<Solution />");
        }

        Write(host.Home, "app/package.json", "{}");
        Write(host.Home, "app/node_modules/react/index.js", "");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("clean", host.Home));

        Assert.IsTrue(File.Exists(Path.Combine(host.Home, "app", "node_modules", "react", "index.js")));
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
        host.Runner.On("git", "check-ignore", 0, "src/Server/Contoso.Server.Api/bin\0");

        using var process = Process.Start(new ProcessStartInfo(app) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(0, await host.RunAsync("clean", folder), host.Output);
            Assert.IsTrue(process.WaitForExit(TimeSpan.FromSeconds(10)));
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
    [DataRow("tools", "")]
    [DataRow(".claude/worktrees/cart/bin", ".claude/worktrees/cart/.git")]
    public async Task Clean_Should_LeaveAnAppRunning_WhenItsFilesStay(string appFolder, string gitFile)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        var app = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, appFolder)).FullName, "Contoso.Server.Api.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), app);

        if (gitFile.Length > 0)
        {
            Write(folder, gitFile, "gitdir: ../../../.git/worktrees/cart");
            Write(folder, "src/obj/project.assets.json", "{}");
            host.Runner.On("git", "check-ignore", 0, "src/obj\0");
        }

        using var process = Process.Start(new ProcessStartInfo(app) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);
            Assert.IsFalse(process.WaitForExit(TimeSpan.FromSeconds(1)), host.Output);
            Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "obj")));
        }
        finally
        {
            if (process.HasExited is false)
            {
                process.Kill();
            }

            process.WaitForExit();
        }
    }

    [TestMethod]
    public async Task Clean_Should_NameAnEditorThatHoldsAnOutput()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);
        Write(folder, "src/Contoso.csproj", "<Project />");
        var library = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "bin")).FullName, "version.dll");
        File.Copy(Path.Combine(Environment.SystemDirectory, "version.dll"), library);
        host.Runner.On("git", "check-ignore", 0, "src/bin\0");

        // Windows PowerShell stands in for an editor that loads one of the project's libraries
        var editor = Path.Combine(host.Root, "notepad++.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), editor);
        var load = $"$kernel = Add-Type -PassThru -Name Kernel -MemberDefinition '[DllImport(\"kernel32\", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibrary(string path);'; $kernel::LoadLibrary('{library}'); Start-Sleep 120";
        using var process = Process.Start(new ProcessStartInfo(editor, ["-NoProfile", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(load))]) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true })!;

        try
        {
            Assert.AreNotEqual("0", await process.StandardOutput.ReadLineAsync());

            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("clean", folder), host.Output);

            Assert.IsFalse(process.HasExited, host.Output);
            StringAssert.Contains(host.FlatOutput, $"notepad++ ({process.Id})");
        }
        finally
        {
            process.Kill();
            process.WaitForExit();
        }
    }

    [TestMethod]
    public async Task Clean_Should_DeleteTheOutputsUnderAFolderWithAnyName()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = CreateProject(host);
        Write(folder, ".gitignore", "obj/\n");
        await GitAsync(folder, "init", "-b", "main");
        Write(folder, "src/Café/obj/project.assets.json", "{}");
        Write(folder, "src/فروشگاه/obj/project.assets.json", "{}");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", folder), host.Output);

        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Café", "obj")), host.Output);
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "فروشگاه", "obj")), host.Output);
    }

    [TestMethod]
    public async Task Clean_Should_KeepTheRepositorysFilesOutOfItsLog()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("git", "check-ignore", 1);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("clean", CreateProject(host)), host.Output);

        Assert.IsTrue(host.Runner.Calls.Single(call => call.Arguments[0] is "ls-files").Quiet);
    }

    [TestMethod]
    public async Task Clean_Should_EndSoon_WhenManyFilesAreInUse()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        var folder = CreateProject(host);

        for (var i = 0; i < 1000; i++)
        {
            Write(folder, $"src/obj/{i}.dll", "x");
        }

        host.Runner.On("git", "check-ignore", 0, "src/obj\0");
        var held = Directory.GetFiles(Path.Combine(folder, "src", "obj")).Select(file => new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)).ToList();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("clean", folder), host.Output);
        }
        finally
        {
            held.ForEach(file => file.Dispose());
        }

        Assert.IsLessThan(TimeSpan.FromSeconds(20), stopwatch.Elapsed);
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
