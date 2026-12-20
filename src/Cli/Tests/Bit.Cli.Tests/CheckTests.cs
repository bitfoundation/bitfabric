using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class CheckTests
{
    private static readonly ProcessResult ZeroTestsRan = new() { ExitCode = 8, Output = "Test run summary: Zero tests ran\n  total: 0\n  failed: 0\n  succeeded: 0\n  skipped: 0\nTest run completed with non-success exit code: 8. No tests ran. See: https://aka.ms/testingplatform/exitcodes\n" };

    private static readonly ProcessResult OneTestPassed = new() { ExitCode = 0, Output = "Test run summary: Passed!\n  total: 1\n  failed: 0\n  succeeded: 1\n  skipped: 0\n" };

    [TestMethod]
    public async Task Check_Should_FormatAndRunOnlyTheTestsThatCoverTheChange()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        var style = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "format" && c.Arguments[1] is "style");
        CollectionAssert.AreEqual(new[] { "format", "style", "Contoso.slnx", "--no-restore", "--severity", "error", "--include", Path.Combine("src", "Server", "Contoso.Server.Api", "Features", "Products", "ProductController.cs"), "--verify-no-changes" }, style.Arguments.ToArray());
        Assert.AreEqual(project, style.WorkingDirectory);

        var format = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "format" && c.Arguments[1] is "whitespace");
        CollectionAssert.AreEqual(new[] { "format", "whitespace", "--folder", ".", "--verify-no-changes" }, format.Arguments.ToArray());
        Assert.AreEqual(project, format.WorkingDirectory);

        var test = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "test");
        CollectionAssert.AreEqual(new[] { "test", "--filter", "FullyQualifiedName~.ProductControllerTests." }, test.Arguments.ToArray());
        Assert.AreEqual(Path.Combine(project, "src", "Tests"), test.WorkingDirectory);
        StringAssert.Contains(host.FlatOutput, "Ready for a pull request");
    }

    [TestMethod]
    public async Task Check_Should_FailWhenTheCodeNeedsFormattingAndSayHowToFixIt()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project);
        var dtos = Path.Combine(project, "src", "Shared", "Dtos");
        host.Runner.On("dotnet", "format whitespace", 2, $"""
            {Path.Combine(dtos, "ProductDto.cs")}(12,1): error WHITESPACE: Fix whitespace formatting. Insert '\s\s\s\s'. [.]
            {Path.Combine(dtos, "CategoryDto.cs")}(30,2): error FINALNEWLINE: Fix final newline. Insert '\n'. [.]
            """);

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        StringAssert.Contains(host.FlatOutput, "2 files need formatting");
        StringAssert.Contains(host.FlatOutput, "ProductDto.cs, CategoryDto.cs");
        StringAssert.Contains(host.FlatOutput, "bit check --fix formats them.");
        StringAssert.Contains(host.FlatOutput, "No C# file changed");
        StringAssert.Contains(host.FlatOutput, "No test covers the change");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("style")), "No C# file changed, so there's no code style to check.");
    }

    [TestMethod]
    public async Task Check_Should_LeaveWhatGitIgnoresAndTheWorktreesInsideTheProjectOutOfTheFormatting()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project);
        host.Runner.On("git", "ls-files --others --exclude-standard", 0, ".claude/worktrees/cart/\nsrc/Shared/Dtos/ProductDto.cs\n");
        host.Runner.On("git", "ls-files --others --ignored --exclude-standard --directory", 0, ".playwright-mcp/\nsrc/Server/Contoso.Server.Api/bin/\n.env\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        var format = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "format" && c.Arguments[1] is "whitespace");
        CollectionAssert.AreEqual(new[] { "format", "whitespace", "--folder", ".", "--exclude", ".playwright-mcp/", "src/Server/Contoso.Server.Api/bin/", ".env", ".claude/worktrees/cart/", "--verify-no-changes" }, format.Arguments.ToArray());
    }

    [TestMethod]
    public async Task Check_Should_FailWhenAChangedFileBreaksTheCodeStyleAndSayHowToFixIt()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");
        var api = Path.Combine(project, "src", "Server", "Contoso.Server.Api");
        var controller = Path.Combine(api, "Features", "Products", "ProductController.cs");
        var csproj = Path.Combine(api, "Contoso.Server.Api.csproj");
        host.Runner.On("dotnet", "format style", 2, $"""
            {controller}(1,1): error IMPORTS: Fix imports ordering. [{csproj}]
            {controller}(3,1): error IDE0161: Convert to file-scoped namespace [{csproj}]
            """);

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api", "--no-tests"), host.Output);

        StringAssert.Contains(host.FlatOutput, "1 file breaks .editorconfig's rules");
        StringAssert.Contains(host.FlatOutput, "ProductController.cs (IMPORTS, IDE0161)");
        StringAssert.Contains(host.FlatOutput, "bit check --fix fixes them.");
    }

    [TestMethod]
    public async Task Check_Should_FixTheCodeStyleOfTheChangedFilesBeforeFormattingTheCode()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api", "--no-tests", "--fix"), host.Output);

        var formats = host.Runner.Calls.Where(c => c.FileName is "dotnet" && c.Arguments[0] is "format").ToList();
        CollectionAssert.AreEqual(new[] { "format", "style", "Contoso.slnx", "--no-restore", "--severity", "error", "--include", Path.Combine("src", "Server", "Contoso.Server.Api", "Features", "Products", "ProductController.cs") }, formats[0].Arguments.ToArray());
        CollectionAssert.AreEqual(new[] { "format", "whitespace", "--folder", "." }, formats[1].Arguments.ToArray());
    }

    [TestMethod]
    public async Task Check_Should_LeaveTheCodeStyleOfBitBoilerplatesOwnSourceAlone()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Write(Path.Combine(project, ".template.config", "template.json"), "{}");
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api", "--no-tests", "--fix"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("style")), "Sorting the usings of bit Boilerplate's source would break its //#if blocks.");
        StringAssert.Contains(host.FlatOutput, "Didn't check the code style");
    }

    [TestMethod]
    public async Task Check_Should_RunTheTestsItIsGivenAndReportTheFailingOnes()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project);
        host.Runner.On("dotnet", "test", 2, "  failed ProductControllerTests.Create_Should_Save (12ms)\nTest run summary: Failed!\n  total: 3\n  failed: 1\n  succeeded: 2\n");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api", "--filter", "TestCategory=UITest"), host.Output);

        var test = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "test");
        CollectionAssert.AreEqual(new[] { "test", "--filter", "TestCategory=UITest" }, test.Arguments.ToArray());
        StringAssert.Contains(host.FlatOutput, "Contoso.Tests has failing tests");
        StringAssert.Contains(host.FlatOutput, "Not ready yet");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.WorkingDirectory?.Contains("E2E", StringComparison.Ordinal) is true), "End-to-end tests run against a deployed app.");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.WorkingDirectory?.Contains("Contoso.Tests.Internal", StringComparison.Ordinal) is true), "The tests under src/Internal never ship, and some run against a deployed app.");
    }

    [TestMethod]
    public async Task Check_Should_CountTheTestsAsTheirResultsFileDoes_NotEachTryOfARetriedOne()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");
        var results = Path.Combine(project, "src", "Tests", "TestResults", "TestResults.trx");
        Write(results, Trx(("Create_Should_Save", "Passed"), ("Opens", "Passed")));
        host.Runner.On("dotnet", "test", 0, $"failed Create_Should_Save (12ms)\n  In process file artifacts produced:\n    - {results}\nTest run summary: Passed!\n  total: 3\n  failed: 1\n  succeeded: 2\n  skipped: 0\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        StringAssert.Contains(host.FlatOutput, "2 passed, 0 failed");
        StringAssert.Contains(host.FlatOutput, "Ready for a pull request");
    }

    [TestMethod]
    public async Task Check_Should_NameOnlyTheTestsThatFailedEveryTry()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");
        var results = Path.Combine(project, "src", "Tests", "TestResults", "TestResults.trx");
        Write(results, Trx(("Create_Should_Save", "Passed"), ("Opens", "Passed"), ("Delete_Should_Remove", "Failed")));
        host.Runner.On("dotnet", "test", 2, $"failed Create_Should_Save (12ms)\nfailed Delete_Should_Remove (3ms)\nfailed Delete_Should_Remove (3ms)\nfailed Delete_Should_Remove (3ms)\n  In process file artifacts produced:\n    - {results}\nTest run summary: Failed!\n  total: 6\n  failed: 4\n  succeeded: 2\n  skipped: 0\n");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        StringAssert.Contains(host.FlatOutput, "2 passed, 1 failed");
        StringAssert.Contains(host.FlatOutput, "Delete_Should_Remove");
        Assert.IsFalse(host.FlatOutput.Contains("Create_Should_Save", StringComparison.Ordinal), "A test that passed on a later try didn't fail.");
    }

    [TestMethod]
    public async Task Check_Should_SkipATestProjectWhoseTestsTheFilterLeavesOut()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project);
        AddWorkbenchTests(project);
        host.Runner.On("dotnet", "test", spec => Path.GetFileName(spec.WorkingDirectory) is "WorkbenchTests" ? ZeroTestsRan : OneTestPassed);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api", "--filter", "FullyQualifiedName~ProductControllerTests"), host.Output);

        Assert.AreEqual(2, host.Runner.Calls.Count(c => c.FileName is "dotnet" && c.Arguments[0] is "test"));
        StringAssert.Contains(host.FlatOutput, "Contoso.Tests passed");
        StringAssert.Contains(host.FlatOutput, "Contoso.WorkbenchTests has no test to run");
        StringAssert.Contains(host.FlatOutput, "Ready for a pull request");
        Assert.IsFalse(host.FlatOutput.Contains("failing tests", StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    public async Task Check_Should_FailWhenTheFilterMatchesNoTestInAnyTestProject()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project);
        AddWorkbenchTests(project);
        host.Runner.On("dotnet", "test", ZeroTestsRan);

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api", "--filter", "FullyQualifiedName~ProductControlerTests"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Contoso.Tests has no test to run");
        StringAssert.Contains(host.FlatOutput, "Contoso.WorkbenchTests has no test to run");
        StringAssert.Contains(host.FlatOutput, "No test matches the filter");
        StringAssert.Contains(host.FlatOutput, "in 2 test projects: FullyQualifiedName~ProductControlerTests");
        StringAssert.Contains(host.FlatOutput, "Not ready yet");
    }

    [TestMethod]
    public async Task Check_Should_SkipTheTestsThatCoverTheChangeWhenNoneOfThemRuns()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Changed(host, project, "src/Server/Contoso.Server.Api/Features/Products/ProductController.cs");
        host.Runner.On("dotnet", "test", ZeroTestsRan);

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Contoso.Tests has no test to run");
        StringAssert.Contains(host.FlatOutput, "Ready for a pull request");
        Assert.IsFalse(host.FlatOutput.Contains("No test matches the filter", StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    public void RelatedTests_Should_FindTheTestClassesThatNameAChangedTypeOrComponent()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Write(Path.Combine(project, ".claude", "worktrees", "cart", ".git"), "gitdir: ../../../.git/worktrees/cart");
        Write(Path.Combine(project, ".claude", "worktrees", "cart", "src", "Tests", "Contoso.Tests.csproj"), "<Project Sdk=\"MSTest.Sdk/4.0.0\" />");
        var check = new ProjectCheck(host.Services, ProjectContext.At(project, "Contoso"));
        var tests = check.TestProjects();

        var related = check.RelatedTests(tests, [
            Path.Combine(project, "src", "Client", "Contoso.Client.Core", "Components", "Pages", "ProductsPage.razor.cs"),
            Path.Combine(project, "src", "Server", "Contoso.Server.Api", "Program.cs")
        ]);

        Assert.AreEqual("Contoso.Tests.csproj", Path.GetFileName(tests.Single()), "The end-to-end tests, the ones under src/Internal and those of a worktree inside the project aren't run.");
        Assert.AreEqual("ProductsPageTests", related.Single().Classes.Single());
        Assert.AreEqual("FullyQualifiedName~.ProductsPageTests.", related.Single().Filter);
        CollectionAssert.AreEquivalent(new[] { "ProductsPage" }, ProjectCheck.DeclaredNames("ProductsPage.razor.cs").ToArray());
    }

    private static void Changed(TestHost host, string project, params string[] files)
    {
        host.Runner.On("git", "rev-parse --show-toplevel", 0, project + "\n");
        host.Runner.On("git", "merge-base HEAD origin/HEAD", 0, "abc123\n");
        host.Runner.On("git", "diff --name-only abc123", 0, string.Join('\n', files));
        host.Runner.On("git", "ls-files --others", 0, "");
    }

    private static string CreateProject(TestHost host)
    {
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "Contoso.Web.slnf"), "{}");
        Write(Path.Combine(project, "src", "Server", "Contoso.Server.Api", "Features", "Products", "ProductController.cs"), "public partial class ProductController : AppControllerBase, IProductController { }");
        Write(Path.Combine(project, "src", "Tests", "Contoso.Tests.csproj"), "<Project Sdk=\"MSTest.Sdk/4.0.0\" />");
        Write(Path.Combine(project, "src", "Tests", "Features", "Products", "ProductControllerTests.cs"), "[TestClass] public class ProductControllerTests { [TestMethod] public void Create_Should_Save() { var client = new ProductController(); } }");
        Write(Path.Combine(project, "src", "Tests", "Features", "Products", "ProductsPageTests.cs"), "[TestClass] public partial class ProductsPageTests { [TestMethod] public void Opens() => Render<ProductsPage>(); }");
        Write(Path.Combine(project, "src", "Tests", "Features", "Identity", "SignInTests.cs"), "[TestClass] public class SignInTests { [TestMethod] public void SignsIn() { } }");
        Write(Path.Combine(project, "src", "Internal", "Contoso.Tests.Internal", "Contoso.Tests.Internal.csproj"), "<Project Sdk=\"MSTest.Sdk/4.0.0\" />");
        Write(Path.Combine(project, "src", "Contoso.Tests.E2E", "Contoso.Tests.E2E.csproj"), "<Project Sdk=\"MSTest.Sdk/4.0.0\" />");
        return project;
    }

    private static void AddWorkbenchTests(string project)
    {
        Write(Path.Combine(project, "src", "WorkbenchTests", "Contoso.WorkbenchTests.csproj"), "<Project Sdk=\"MSTest.Sdk/4.0.0\" />");
        Write(Path.Combine(project, "src", "WorkbenchTests", "Features", "Boards", "BoardsPageTests.cs"), "[TestClass] public class BoardsPageTests { [TestMethod] public void Opens() { } }");
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>A results file as --report-trx writes it: one result for each test, its last try's.</summary>
    private static string Trx(params (string Test, string Outcome)[] results) => $"""
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            {string.Join("\n    ", results.Select(r => $"<UnitTestResult testName=\"{r.Test}\" outcome=\"{r.Outcome}\" />"))}
          </Results>
          <ResultSummary outcome="Completed">
            <Counters total="{results.Length}" executed="{results.Length}" passed="{results.Count(r => r.Outcome is "Passed")}" failed="{results.Count(r => r.Outcome is "Failed")}" error="0" timeout="0" aborted="0" />
          </ResultSummary>
        </TestRun>
        """;
}
