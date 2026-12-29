using System.Text;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class RenameTests
{
    private static readonly byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. "Old OldDb com.companyname.old"u8];

    private static readonly byte[] blob = [0x00, 0x01, .. "namespace Old.Server.Api;"u8, 0x00];

    [TestMethod]
    public async Task Rename_Should_ReplaceTheNameEverywhereAndKeepTheRest()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        host.Runner.On("git", "status --porcelain", 0, "");

        var exitCode = await host.RunAsync("rename", "Contoso.Shop", folder);

        Assert.AreEqual(0, exitCode, host.Output);
        Assert.AreEqual("Contoso.Shop", ProjectContext.FindProjectName(folder));

        var api = Path.Combine(folder, "src", "Server", "Contoso.Shop.Server.Api");
        var core = Path.Combine(folder, "src", "Client", "Contoso.Shop.Client.Core");

        Assert.IsFalse(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Server", "Old.Server.Api")));
        Assert.AreEqual("<Solution>\n  <Project Path=\"src/Server/Contoso.Shop.Server.Api/Contoso.Shop.Server.Api.csproj\" />\n</Solution>\n", File.ReadAllText(Path.Combine(folder, "Contoso.Shop.slnx")));
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder, "Contoso.Shop.Web.slnf")), "\"path\": \"Contoso.Shop.slnx\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(api, "Contoso.Shop.Server.Api.csproj")), "<RootNamespace>Contoso.Shop.Server.Api</RootNamespace>");

        var code = File.ReadAllBytes(Path.Combine(api, "Data", "AppDbContext.cs"));
        CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, code[..3]);
        Assert.AreEqual("namespace Contoso.Shop.Server.Api.Data;\n\npublic class AppDbContext\n{\n    public const string Database = \"Contoso.ShopDb\";\n    public const string Words = \"Bold Golden MyOldValue Unfold\";\n}\n", Encoding.UTF8.GetString(code[3..]));

        Assert.AreEqual("@echo off\r\ndotnet run --project src\\Server\\Contoso.Shop.Server.Api\r\necho contoso.shop-e2e\r\n", File.ReadAllText(Path.Combine(folder, "run.cmd")));
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder, "src", "Client", "Contoso.Shop.Client.Maui", "Contoso.Shop.Client.Maui.csproj")), "<ApplicationId>com.companyname.contoso.shop</ApplicationId>");

        Assert.IsFalse(Directory.Exists(Path.Combine(api, "bin")));
        Assert.IsFalse(Directory.Exists(Path.Combine(api, "obj")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, ".vs")));

        Assert.AreEqual("module.exports = 'Old.Server.Api';", File.ReadAllText(Path.Combine(core, "node_modules", "old-package", "bin", "Old.js")));
        CollectionAssert.AreEqual(png, File.ReadAllBytes(Path.Combine(api, "wwwroot", "Contoso.Shop.png")));
        CollectionAssert.AreEqual(blob, File.ReadAllBytes(Path.Combine(api, "Contoso.Shop.dat")));

        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet" && c.Arguments.FirstOrDefault() is "build-server"));
        StringAssert.Contains(host.FlatOutput, "bit setup");
    }

    [TestMethod]
    public async Task Rename_Should_LeaveFilesAndFoldersAloneWhenAFileCantBeChanged()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        host.Runner.On("git", "status --porcelain", 0, "");
        var csproj = Path.Combine(folder, "src", "Server", "Old.Server.Api", "Old.Server.Api.csproj");

        using (File.Open(csproj, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);
        }

        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        StringAssert.Contains(File.ReadAllText(csproj), "<RootNamespace>Old.Server.Api</RootNamespace>");
        Assert.IsEmpty(Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories));
    }

    [TestMethod]
    public async Task Rename_Should_KeepTheOldNameUntilEverythingIsRenamed()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        host.Runner.On("git", "status --porcelain", 0, "");
        var blocker = Directory.CreateDirectory(Path.Combine(folder, "src", "Server", "Contoso.Shop.Server.Api")).FullName;

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);
        Assert.AreEqual("Old", ProjectContext.FindProjectName(folder));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));

        Directory.Delete(blocker);

        Assert.AreEqual(0, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);
        Assert.AreEqual("Contoso.Shop", ProjectContext.FindProjectName(folder));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Shop.slnx")));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Server", "Contoso.Shop.Server.Api", "Contoso.Shop.Server.Api.csproj")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Server", "Old.Server.Api")));
    }

    [TestMethod]
    public async Task Rename_Should_RefuseAGitRepositoryWithChanges()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        host.Runner.On("git", "status --porcelain", 0, " M Old.slnx\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder, "--yes"));

        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsTrue(Directory.Exists(Path.Combine(folder, "src", "Server", "Old.Server.Api", "bin")));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet"));
    }

    [TestMethod]
    public async Task Rename_Should_AskBeforeRenamingAFolderGitCantRestore()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder));
        StringAssert.Contains(host.FlatOutput, "--yes");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));

        var prompter = new ScriptedPrompter().On("isn't in a git repository", false);
        using var interactive = new TestHost(HostOs.Linux, prompter: prompter);
        var other = CreateProject(interactive);
        interactive.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(0, await interactive.RunAsync("rename", "Contoso.Shop", other));
        Assert.AreEqual("no", prompter.Find("isn't in a git repository")!.Preselected.Single());
        Assert.IsTrue(File.Exists(Path.Combine(other, "Old.slnx")));

        Assert.AreEqual(0, await host.RunAsync("rename", "Contoso.Shop", folder, "--yes"), host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Shop.slnx")));
    }

    [TestMethod]
    public async Task Rename_Should_RejectAnInvalidNameWithASuggestion()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "contoso-shop", folder));
        StringAssert.Contains(host.Output, "bit rename ContosoShop");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_RefuseANameThatIsATypeInTheProject()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);
        Write(Path.Combine(folder, "src", "Client", "Old.Client.Core", "Components", "Shop.razor"), "<h1>Shop</h1>\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder, "--yes"));
        StringAssert.Contains(host.FlatOutput, "bit rename Contoso.MyShop");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_RefuseANameThatStartsWithANamespaceOfTheProject()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Server.Shop", folder, "--yes"));
        StringAssert.Contains(host.FlatOutput, "bit rename MyServer.Shop");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_RefuseAProjectNamedLikeOneOfItsTypes()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);
        Write(Path.Combine(folder, "src", "Server", "Old.Server.Api", "Components", "Old.razor.cs"), "namespace Old.Server.Api.Components;\n\npublic partial class Old;\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder, "--yes"));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_KeepTheNativeAppsAppIdValid()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Магазин", folder, "--yes"));
        StringAssert.Contains(host.FlatOutput, "com.companyname.магазин");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_LeaveAProjectWithTheSameNameAlone()
    {
        using var host = new TestHost();
        var folder = CreateProject(host);

        Assert.AreEqual(0, await host.RunAsync("rename", "Old", folder));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Rename_Should_RequireAProjectFolder()
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop"));
    }

    [TestMethod]
    public void Replace_Should_MatchOnlyTheNameOnItsOwn()
    {
        var dotted = new ProjectRenamer("Old.App", "Contoso.Shop");

        Assert.AreEqual("Contoso.Shop.Server Contoso_Shop contoso.shop-e2e XOld.App my_old.app Contoso.ShopDb", dotted.Replace("Old.App.Server Old_App old.app-e2e XOld.App my_old.app Old.AppDb"));

        var growing = new ProjectRenamer("Shop", "ShopHub");

        Assert.AreEqual("ShopHub.Server ShopHubDb shophub-e2e com.companyname.shophub Workshop Shopping shopping Shops", growing.Replace("Shop.Server ShopDb shop-e2e com.companyname.shop Workshop Shopping shopping Shops"));

        var text = "nothing to see";
        Assert.AreSame(text, growing.Replace(text));
    }

    [TestMethod]
    public void Replace_Should_LeaveTheNamesACommonWordIsPartOf()
    {
        var app = new ProjectRenamer("App", "Contoso.Shop");

        Assert.AreEqual("<FrameworkReference Include=\"Microsoft.AspNetCore.App\" />", app.Replace("<FrameworkReference Include=\"Microsoft.AspNetCore.App\" />"));
        Assert.AreEqual("var app = builder.Build(); AppDomain.CurrentDomain AppDbContext Contoso.ShopDb.db Contoso.ShopJobDb.db <ApplicationId>com.companyname.contoso.shop</ApplicationId>",
            app.Replace("var app = builder.Build(); AppDomain.CurrentDomain AppDbContext AppDb.db AppJobDb.db <ApplicationId>com.companyname.app</ApplicationId>"));

        var web = new ProjectRenamer("Web", "Contoso");

        Assert.AreEqual("<Project Sdk=\"Microsoft.NET.Sdk.Web\">", web.Replace("<Project Sdk=\"Microsoft.NET.Sdk.Web\">"));
        Assert.AreEqual("Contoso.Web.slnf src/Server/Contoso.Server.Web Microsoft.AspNetCore.Components.WebAssembly WebAssemblyHostBuilder _framework/blazor.web.js",
            web.Replace("Web.Web.slnf src/Server/Web.Server.Web Microsoft.AspNetCore.Components.WebAssembly WebAssemblyHostBuilder _framework/blazor.web.js"));

        var test = new ProjectRenamer("Test", "Contoso");

        Assert.AreEqual("[TestMethod] Microsoft.NET.Test.Sdk dotnet test test@bitfabric.co /iPad/.test(agent) contoso-e2e Projects.Contoso_Server_Api",
            test.Replace("[TestMethod] Microsoft.NET.Test.Sdk dotnet test test@bitfabric.co /iPad/.test(agent) test-e2e Projects.Test_Server_Api"));

        var lowercase = new ProjectRenamer("shop", "Contoso");

        Assert.AreEqual("Contoso.Server.Api com.companyname.contoso contoso-e2e", lowercase.Replace("shop.Server.Api com.companyname.shop shop-e2e"));
    }

    [TestMethod]
    public async Task Rename_Should_LeaveTheWorktreesInsideTheProjectAlone()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        var cart = Path.Combine(folder, ".claude", "worktrees", "cart");
        Write(Path.Combine(cart, ".git"), "gitdir: ../../../.git/worktrees/cart");
        Write(Path.Combine(cart, "Old.Server.Api", "Cart.cs"), "namespace Old.Server.Api;");
        Write(Path.Combine(cart, "Old.Server.Api", "obj", "project.assets.json"), "{}");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);

        Assert.AreEqual("namespace Old.Server.Api;", File.ReadAllText(Path.Combine(cart, "Old.Server.Api", "Cart.cs")));
        Assert.IsTrue(File.Exists(Path.Combine(cart, "Old.Server.Api", "obj", "project.assets.json")));
    }

    [TestMethod]
    public async Task Rename_Should_LeaveTheHomeFolderAlone()
    {
        using var host = new TestHost(HostOs.Linux);
        Write(Path.Combine(host.Home, "Old.slnx"), "<Solution />");
        Write(Path.Combine(host.Home, "tools", "bin", "run.sh"), "");
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", host.Home, "--yes"), host.Output);

        Assert.IsTrue(File.Exists(Path.Combine(host.Home, "Old.slnx")));
        Assert.IsTrue(File.Exists(Path.Combine(host.Home, "tools", "bin", "run.sh")));
    }

    [TestMethod]
    public async Task Rename_Should_StopWhenGitCantTellWhatIsntCommitted()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        Write(Path.Combine(folder, ".git", "HEAD"), "ref: refs/heads/main");
        host.Runner.On("git", "rev-parse", 128, $"fatal: detected dubious ownership in repository at '{folder}'");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder, "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, "dubious ownership");
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
    }

    [TestMethod]
    public async Task Rename_Should_SeeANewFile_WhenGitIsSetToHideThem()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = await CreateRepositoryAsync(host);
        await GitAsync(folder, "config", "status.showUntrackedFiles", "no");
        Write(Path.Combine(folder, "cart.md"), "# Cart");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);

        Assert.IsTrue(File.Exists(Path.Combine(folder, "Old.slnx")));
    }

    [TestMethod]
    public async Task Rename_Should_KeepAToolsFolderGitTracks()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = await CreateRepositoryAsync(host);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);

        Assert.IsTrue(File.Exists(Path.Combine(folder, "tools", "bin", "backup.sh")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Server", "Contoso.Shop.Server.Api", "obj")));
    }

    [TestMethod]
    public async Task Rename_Should_SayHowToUndoItWithGit()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = await CreateRepositoryAsync(host);
        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);

        StringAssert.Contains(host.FlatOutput, "git checkout . and git clean -fd .");
        await GitAsync(folder, "checkout", ".");
        await GitAsync(folder, "clean", "-fd", ".");

        Assert.AreEqual("", (await GitAsync(folder, "status", "--porcelain")).Trim());
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Server", "Old.Server.Api", "Old.Server.Api.csproj")));
        Assert.IsFalse(Directory.Exists(Path.Combine(folder, "src", "Server", "Contoso.Shop.Server.Api")));
    }

    [TestMethod]
    public async Task Rename_Should_SayToUndoAHalfFirst()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var folder = await CreateRepositoryAsync(host);
        var blocker = Path.Combine(folder, "src", "Server", "Old.Shop.Server.Api");
        // A worktree's folder, which rename doesn't rename, whatever order the file system lists the folders in
        Write(Path.Combine(blocker, ".git"), "gitdir: elsewhere");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("rename", "Old.Shop", folder), host.Output);

        StringAssert.Contains(host.FlatOutput, "git checkout . and git clean -fd .");
        Assert.DoesNotContain("bit setup", host.FlatOutput, "A half rename doesn't build.");
        await GitAsync(folder, "checkout", ".");
        await GitAsync(folder, "clean", "-fd", ".");

        if (Directory.Exists(blocker))
        {
            Directory.Delete(blocker, recursive: true);
        }

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Old.Shop", folder), host.Output);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Server", "Old.Shop.Server.Api", "Old.Shop.Server.Api.csproj")));
        Assert.DoesNotContain("Old.Shop.Shop", File.ReadAllText(Path.Combine(folder, "Old.Shop.slnx")));
    }

    [TestMethod]
    public async Task Rename_Should_SayThatTheAppStartsWithANewDatabase()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        Write(Path.Combine(folder, "src", "Server", "Old.Server.AppHost", "Old.Server.AppHost.csproj"), "<Project />");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);

        StringAssert.Contains(host.FlatOutput, "new development database");
    }

    [TestMethod]
    public async Task Rename_Should_SayNothingOfANewDatabase_WhenItsFileIsInTheProject()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        var api = Path.Combine(folder, "src", "Server", "Old.Server.Api");
        host.Runner.On("git", "rev-parse", 0, folder);
        Write(Path.Combine(api, "Old.Server.Api.csproj"), "<Project><ItemGroup><PackageReference Include=\"Microsoft.EntityFrameworkCore.Sqlite\" /></ItemGroup></Project>");
        Write(Path.Combine(api, "appsettings.json"), "{ \"ConnectionStrings\": { \"database\": \"Data Source=App_Data/OldDb.db;\" } }");
        Write(Path.Combine(api, "App_Data", "OldDb.db"), "data");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso", folder), host.Output);

        Assert.DoesNotContain("new development database", host.FlatOutput);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "src", "Server", "Contoso.Server.Api", "App_Data", "ContosoDb.db")), "The app finds its data.");
    }

    [TestMethod]
    public async Task Rename_Should_PassOverAFileTooBigToBeSource()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);

        using (var backup = File.Create(Path.Combine(folder, "customers.bak")))
        {
            backup.SetLength(int.MaxValue + 1L);
        }

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);
    }

    [TestMethod]
    public async Task Rename_Should_PassOverAFolderTheAccountCantRead()
    {
        // root reads every folder
        if (OperatingSystem.IsWindows() || Environment.UserName is "root")
            return;

        using var host = new TestHost(HostOs.Linux);
        var folder = CreateProject(host);
        host.Runner.On("git", "rev-parse", 0, folder);
        var data = Directory.CreateDirectory(Path.Combine(folder, "data", "pg")).FullName;
        File.SetUnixFileMode(data, UnixFileMode.None);

        try
        {
            Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("rename", "Contoso.Shop", folder), host.Output);
            Assert.IsTrue(File.Exists(Path.Combine(folder, "Contoso.Shop.slnx")));
        }
        finally
        {
            File.SetUnixFileMode(data, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [TestMethod]
    public async Task Rename_Should_SayThatANameHasNoSpaces()
    {
        using var host = new TestHost();
        CreateProject(host);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("rename", "My", "App"));

        StringAssert.Contains(host.FlatOutput, "App doesn't exist");
        StringAssert.Contains(host.FlatOutput, "no spaces");
    }

    /// <summary>The project, committed to a repository of its own, with a script git tracks in tools/bin.</summary>
    private static async Task<string> CreateRepositoryAsync(TestHost host)
    {
        var folder = CreateProject(host);
        Write(Path.Combine(folder, ".gitignore"), "[Bb]in/\n!/tools/bin/\n[Oo]bj/\n.vs/\nnode_modules/\n");
        Write(Path.Combine(folder, "tools", "bin", "backup.sh"), "echo Old.Server.Api");
        await GitAsync(folder, "init", "-b", "main");
        await GitAsync(folder, "add", ".");
        await GitAsync(folder, "commit", "--quiet", "-m", "First");
        return folder;
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        var result = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(1) });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
        return result.Output;
    }

    private static string CreateProject(TestHost host)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Old")).FullName;
        var api = Path.Combine(folder, "src", "Server", "Old.Server.Api");
        var core = Path.Combine(folder, "src", "Client", "Old.Client.Core");

        Write(Path.Combine(folder, "Old.slnx"), "<Solution>\n  <Project Path=\"src/Server/Old.Server.Api/Old.Server.Api.csproj\" />\n</Solution>\n");
        Write(Path.Combine(folder, "Old.Web.slnf"), "{\n  \"solution\": {\n    \"path\": \"Old.slnx\",\n    \"projects\": [ \"src\\\\Server\\\\Old.Server.Api\\\\Old.Server.Api.csproj\" ]\n  }\n}\n");
        Write(Path.Combine(folder, "run.cmd"), "@echo off\r\ndotnet run --project src\\Server\\Old.Server.Api\r\necho old-e2e\r\n");
        Write(Path.Combine(api, "Old.Server.Api.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n  <PropertyGroup>\n    <RootNamespace>Old.Server.Api</RootNamespace>\n  </PropertyGroup>\n</Project>\n");
        Write(Path.Combine(folder, "src", "Client", "Old.Client.Maui", "Old.Client.Maui.csproj"), "<Project>\n  <PropertyGroup>\n    <ApplicationId>com.companyname.old</ApplicationId>\n  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(api, "Data")).FullName, "AppDbContext.cs"),
            "namespace Old.Server.Api.Data;\n\npublic class AppDbContext\n{\n    public const string Database = \"OldDb\";\n    public const string Words = \"Bold Golden MyOldValue Unfold\";\n}\n", new UTF8Encoding(true));
        Write(Path.Combine(api, "bin", "Debug", "Old.Server.Api.dll"), "MZ");
        Write(Path.Combine(api, "obj", "project.assets.json"), "{ \"project\": \"Old.Server.Api\" }");
        Write(Path.Combine(folder, ".vs", "Old", "v17", ".suo"), "Old");
        Write(Path.Combine(core, "node_modules", "old-package", "bin", "Old.js"), "module.exports = 'Old.Server.Api';");
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(api, "wwwroot")).FullName, "Old.png"), png);
        File.WriteAllBytes(Path.Combine(api, "Old.dat"), blob);

        host.Runner.On("git", "check-ignore", spec => new ProcessResult { ExitCode = 0, Output = string.Join('\0', spec.StandardInput!.Split('\0').Where(path => Path.GetFileName(path) is "bin" or "obj" or ".vs")) });

        return folder;
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
