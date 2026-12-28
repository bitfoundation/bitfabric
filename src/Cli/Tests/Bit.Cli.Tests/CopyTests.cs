using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Keys;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

/// <summary>Each project is the test host's working folder, so its copies go beside that one, in the host's root.</summary>
[TestClass]
public class CopyTests
{
    private const string ProjectId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";

    private const string SecretsId = "AC87AA5B-4B37-5030-8468-2D5DF24AF256";

    private static readonly VapidKeys webPush = VapidKeys.Create();

    [TestMethod]
    public async Task Copy_Should_MakeAProjectOfItsOwn()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        var project = await CreateProjectAsync(host);
        var before = Snapshot(project);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("copy", "Contoso.Shop"), host.Output);

        var copy = Path.Combine(host.Root, "Contoso.Shop");
        var api = Path.Combine(copy, "src", "Server", "Contoso.Shop.Server.Api");
        Assert.AreEqual("Contoso.Shop", ProjectContext.FindProjectName(copy));
        StringAssert.Contains(File.ReadAllText(Path.Combine(api, "Contoso.Shop.Server.Api.csproj")), "<RootNamespace>Contoso.Shop.Server.Api</RootNamespace>");
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy, "src", "Client", "Contoso.Shop.Client.Maui", "Contoso.Shop.Client.Maui.csproj")), "<ApplicationId>com.companyname.contoso.shop</ApplicationId>");
        Assert.IsFalse(Directory.EnumerateFileSystemEntries(copy, "*", SearchOption.AllDirectories).Any(path => Path.GetRelativePath(copy, path).Contains("Old", StringComparison.Ordinal)));

        var bitJson = JsonNode.Parse(File.ReadAllText(Path.Combine(copy, "bit.json")))!;
        var id = bitJson["projectId"]!.GetValue<string>();
        Assert.AreNotEqual(ProjectId, id);
        Assert.AreEqual("Contoso.Shop", bitJson["name"]!.GetValue<string>());
        StringAssert.Contains(File.ReadAllText(Path.Combine(copy, ".mcp.json")), $"project={id}");

        // The project it copied is as it was, but for its build outputs
        Assert.IsFalse(Directory.Exists(Path.Combine(project, "src", "Server", "Old.Server.Api", "bin")));
        CollectionAssert.AreEqual(before, Snapshot(project));

        // The trial is a new project's: it names the copy's id and its own first commit
        var trial = JsonNode.Parse(host.BitFabric.Requests.Single())!;
        Assert.AreEqual(id, trial["project"]!.GetValue<string>());
        Assert.AreEqual("Contoso.Shop", trial["name"]!.GetValue<string>());
        Assert.AreEqual((await GitAsync(copy, "rev-list", "--max-parents=0", "HEAD")).Trim(), trial["commit"]!.GetValue<string>());
        Assert.AreEqual(host.BitFabric.Trials[Guid.Parse(id)], bitJson["license"]!.GetValue<string>());
        Assert.AreEqual("Add the project's trial license\nCreate Contoso.Shop with bit copy", (await GitAsync(copy, "log", "--format=%s")).ReplaceLineEndings("\n").Trim());
        Assert.AreEqual("", (await GitAsync(copy, "status", "--porcelain")).Trim());
        StringAssert.Contains(host.FlatOutput, "bit setup");
    }

    [TestMethod]
    public async Task Copy_Should_TakeWhatGitKnowsAsItIsOnTheDisk()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        var project = await CreateProjectAsync(host);
        Write(project, "docs/Notes about Old [draft].md", "Changed since the commit");
        Write(project, "docs/new.md", "Not in git yet");
        File.Delete(Path.Combine(project, "docs", "gone.md"));
        await GitAsync(project, "worktree", "add", ".claude/worktrees/cart");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("copy", "Contoso"), host.Output);

        var copy = Path.Combine(host.Root, "Contoso");
        Assert.AreEqual("Changed since the commit", File.ReadAllText(Path.Combine(copy, "docs", "Notes about Contoso [draft].md")));
        StringAssert.Contains(host.FlatOutput, "you haven't committed came along");

        var tracked = (await GitAsync(copy, "-c", "core.quotePath=false", "ls-files", "--stage")).ReplaceLineEndings("\n");
        StringAssert.Contains(tracked, "\tdocs/new.md\n");
        StringAssert.Contains(tracked, "\tsrc/Client/Contoso.Client.Web/wwwroot/brand.css\n", "git ignores it and the project tracks it.");
        StringAssert.Matches(tracked, new Regex("^100755 .*\tdeploy/Contoso.sh$", RegexOptions.Multiline));
        StringAssert.Matches(tracked, new Regex("^100755 .*\t.githooks/pre-commit$", RegexOptions.Multiline));

        foreach (var left in new[] { ".env", "docs/gone.md", ".claude", "src/Server/Contoso.Server.Api/bin" })
        {
            Assert.IsFalse(Path.Exists(Path.Combine(copy, left)), $"{left} came along.");
        }
    }

    [TestMethod]
    public async Task Copy_Should_ShareNothingBitNewMakesAtRandom()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        var project = await CreateProjectAsync(host);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("copy", "Contoso"), host.Output);

        var copy = Path.Combine(host.Root, "Contoso");
        var api = Path.Combine(copy, "src", "Server", "Contoso.Server.Api");
        var web = Path.Combine(copy, "src", "Client", "Contoso.Client.Web");

        var secretsId = Regex.Match(File.ReadAllText(Path.Combine(api, "Contoso.Server.Api.csproj")), "<UserSecretsId>(.*)</UserSecretsId>").Groups[1].Value;
        Assert.IsTrue(Guid.TryParse(secretsId, out _));
        Assert.AreNotEqual(SecretsId, secretsId);

        var launchSettings = JsonNode.Parse(File.ReadAllText(Path.Combine(api, "Properties", "launchSettings.json")))!;
        var port = new Uri(launchSettings["profiles"]!["http"]!["applicationUrl"]!.GetValue<string>()).Port;
        Assert.IsTrue(port is not 5030 and > 5000 and < 6000, $"{port}");
        Assert.AreEqual($@"C:\DockerVolumes\{secretsId}", launchSettings["profiles"]!["http"]!["volumes"]!.GetValue<string>());
        Assert.AreEqual($"{port}", launchSettings["profiles"]!["http"]!["httpPort"]!.GetValue<string>());
        Assert.AreEqual($$"""{ "forwardPorts": [ {{port}}, 8080 ] }""", File.ReadAllText(Path.Combine(copy, ".devcontainer", "devcontainer.json")));
        Assert.AreEqual("""{ "id": "bitContoso", "name": "Contoso", "related_applications": [{ "id": "com.companyname.contoso" }] }""", File.ReadAllText(Path.Combine(web, "wwwroot", "manifest.json")));
        Assert.AreEqual("http://localhost:4317", launchSettings["profiles"]!["http"]!["OTEL_EXPORTER_OTLP_ENDPOINT"]!.GetValue<string>(), "A port of another app's.");

        // The seeded password's hash in the migrations needs its salt
        Assert.AreEqual($"// http://10.0.2.2:{port}/ of 5030\nHashSeedPassword(\"12345678\", Guid.Parse(\"{SecretsId}\"));\n", File.ReadAllText(Path.Combine(api, "UserConfiguration.cs")));

        var publicKey = JsonNode.Parse(File.ReadAllText(Path.Combine(web, "appsettings.Development.json")))!["AdsPushVapid"]!["PublicKey"]!.GetValue<string>();
        var privateKey = JsonNode.Parse(File.ReadAllText(Path.Combine(api, "appsettings.Development.json")))!["AdsPushVapid"]!["PrivateKey"]!.GetValue<string>();
        Assert.AreNotEqual(webPush.PublicKey, publicKey);
        Assert.AreEqual(publicKey, PublicKeyOf(privateKey), "The two files hold one pair.");

        var certificate = AppCertificates.List(api).Single();
        Assert.IsNull(certificate.Problem);
        Assert.AreNotEqual(AppCertificates.List(Path.Combine(project, "src", "Server", "Old.Server.Api"))[0].Thumbprint, certificate.Thumbprint);
        Assert.HasCount(2, AppCertificates.List(Path.Combine(project, "src", "Server", "Old.Server.Api")));
    }

    [TestMethod]
    public async Task Copy_Should_SayWhatIsStillTheFirstProjects()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        host.BitFabric.Online = false;
        await CreateProjectAsync(host, appId: "com.tailwind.traders");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("copy", "Contoso"), host.Output);

        StringAssert.Contains(host.FlatOutput, "the app id in src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj");
        StringAssert.Contains(host.FlatOutput, "bit pipeline");
        StringAssert.Contains(host.FlatOutput, "run bit license to get it", "Without bit Fabric the copy is made, with no license yet.");
        Assert.IsNull(JsonNode.Parse(File.ReadAllText(Path.Combine(host.Root, "Contoso", "bit.json")))!["license"]);
    }

    [TestMethod]
    [DataRow("old", "is the name of the project to copy")]
    [DataRow("contoso-shop", "bit copy ContosoShop")]
    [DataRow("Taken", "already exists and isn't empty")]
    public async Task Copy_Should_RefuseANameBeforeAnythingHappens(string name, string why)
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        var project = await CreateProjectAsync(host);
        Write(host.Root, "Taken/readme.md", "Someone's");
        var beside = Directory.GetFileSystemEntries(host.Root);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("copy", name));

        StringAssert.Contains(host.FlatOutput, why);
        CollectionAssert.AreEqual(beside, Directory.GetFileSystemEntries(host.Root));
        Assert.IsTrue(Directory.Exists(Path.Combine(project, "src", "Server", "Old.Server.Api", "bin")));
    }

    [TestMethod]
    public async Task Copy_Should_NeedAProjectThatIsInGit()
    {
        using var host = NewHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("copy", "Contoso"));
        StringAssert.Contains(host.FlatOutput, "isn't in a bit Boilerplate project");

        WriteProject(host.WorkingDirectory, "com.companyname.old");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("copy", "Contoso"));
        StringAssert.Contains(host.FlatOutput, "Commit the project to git first");
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Root, "Contoso")));
        Assert.IsTrue(Directory.Exists(Path.Combine(host.WorkingDirectory, "src", "Server", "Old.Server.Api", "bin")));
    }

    [TestMethod]
    public async Task Copy_Should_LeaveNothingOfAnUnfinishedCopy()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = NewHost();
        using var identity = new GitIdentity(host.Root);
        var project = await CreateProjectAsync(host);
        Write(project, "docs/Old.md", "");
        Write(project, "docs/Contoso.md", "The renamed Old.md has no place beside it");
        var before = Snapshot(project);

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("copy", "Contoso"));

        StringAssert.Contains(host.FlatOutput, "already exists");
        StringAssert.Contains(host.FlatOutput, "Contoso wasn't created");
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Root, "Contoso")));
        CollectionAssert.AreEqual(before, Snapshot(project));
        Assert.IsEmpty(host.BitFabric.Requests);
    }

    private static TestHost NewHost()
    {
        var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        host.BitFabric.Online = true;
        host.Services.License.PublicKeys = [host.BitFabric.PublicKey];

        return host;
    }

    private static async Task<string> CreateProjectAsync(TestHost host, string appId = "com.companyname.old")
    {
        var project = host.WorkingDirectory;
        WriteProject(project, appId);

        await GitAsync(project, "init", "-b", "main");
        await GitAsync(project, "add", ".");
        await GitAsync(project, "add", "-f", "src/Client/Old.Client.Web/wwwroot/brand.css");
        await GitAsync(project, "add", "--chmod=+x", "deploy/Old.sh");
        await GitAsync(project, "commit", "-m", "First");

        return project;
    }

    private static void WriteProject(string project, string appId)
    {
        const string api = "src/Server/Old.Server.Api";
        const string web = "src/Client/Old.Client.Web";

        Write(project, "Old.slnx", $"<Solution><Project Path=\"{api}/Old.Server.Api.csproj\" /></Solution>");
        Write(project, "Old.Web.slnf", "{ \"solution\": { \"path\": \"Old.slnx\", \"projects\": [] } }");
        Write(project, "bit.json", $$"""{ "template": "bit-bp", "version": "11.0.0", "name": "Old", "projectId": "{{ProjectId}}", "license": "bfl1.old.old", "options": {} }""");
        Write(project, ".mcp.json", $$"""{ "mcpServers": { "bitplatform": { "url": "https://api.bitfabric.co/public-mcp?project={{ProjectId}}" } } }""");
        Write(project, ".gitignore", "bin/\n.env\n*.css\n");
        Write(project, ".githooks/pre-commit", "#!/bin/sh\n");
        Write(project, ".env", "OpenAI__ApiKey=local");
        Write(project, "deploy/Old.sh", "#!/bin/sh\n");
        Write(project, "docs/Notes about Old [draft].md", "As committed");
        Write(project, "docs/gone.md", "");
        Write(project, "src/Client/Old.Client.Maui/Old.Client.Maui.csproj", $"<Project><PropertyGroup><ApplicationId>{appId}</ApplicationId></PropertyGroup></Project>");
        Write(project, $"{web}/wwwroot/brand.css", ":root { --brand: teal; }");
        Write(project, $"{web}/appsettings.Development.json", $$"""{ "AdsPushVapid": { "PublicKey": "{{webPush.PublicKey}}" } }""");
        Write(project, $"{web}/wwwroot/manifest.json", """{ "id": "bitOld", "name": "Old", "related_applications": [{ "id": "com.companyname.old" }] }""");
        Write(project, ".devcontainer/devcontainer.json", """{ "forwardPorts": [ 5030, 8080 ] }""");
        Write(project, $"{api}/appsettings.Development.json", $$"""{ "AdsPushVapid": { "Subject": "mailto:you@example.com", "PrivateKey": "{{webPush.PrivateKey}}" } }""");
        Write(project, $"{api}/bin/Debug/Old.Server.Api.dll", "MZ");
        Write(project, $"{api}/UserConfiguration.cs", $"// http://10.0.2.2:5030/ of 5030\nHashSeedPassword(\"12345678\", Guid.Parse(\"{SecretsId}\"));\n");
        Write(project, $"{api}/Old.Server.Api.csproj", $"<Project>\n  <RootNamespace>Old.Server.Api</RootNamespace>\n  <UserSecretsId>{SecretsId}</UserSecretsId>\n</Project>\n");
        Write(project, $"{api}/Properties/launchSettings.json", $$"""
            {
              "profiles": {
                "http": {
                  "applicationUrl": "http://localhost:5030",
                  "httpPort": "5030",
                  "volumes": "C:\\DockerVolumes\\{{SecretsId}}",
                  "OTEL_EXPORTER_OTLP_ENDPOINT": "http://localhost:4317"
                }
              }
            }
            """);

        var certificates = Path.Combine(project, "src", "Server", "Old.Server.Api");
        AppCertificates.Write(certificates, AppCertificates.ActiveName, AppCertificates.CreateDevelopment());
        AppCertificates.Retire(certificates, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        AppCertificates.Write(certificates, AppCertificates.ActiveName, AppCertificates.CreateDevelopment());
    }

    /// <summary>Every file of the project but its build outputs, git's included, with its content.</summary>
    private static string[] Snapshot(string project) => [.. Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(project, file).Replace('\\', '/')).Where(file => file.Contains("/bin/", StringComparison.Ordinal) is false && file is not ".git/index").Order(StringComparer.Ordinal)
        .Select(file => $"{file} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(project, file))))}")];

    private static string PublicKeyOf(string privateKey)
    {
        using var key = System.Security.Cryptography.ECDsa.Create(new System.Security.Cryptography.ECParameters { Curve = System.Security.Cryptography.ECCurve.NamedCurves.nistP256, D = System.Buffers.Text.Base64Url.DecodeFromChars(privateKey) });
        var point = key.ExportParameters(includePrivateParameters: false).Q;

        return System.Buffers.Text.Base64Url.EncodeToString([0x04, .. point.X!, .. point.Y!]);
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, result.Output);

        return result.Output;
    }

    private static void Write(string folder, string path, string content)
    {
        var file = Path.Combine(folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
