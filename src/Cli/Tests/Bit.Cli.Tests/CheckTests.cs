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

        var format = host.Runner.Calls.Single(c => c.FileName is "dotnet" && c.Arguments[0] is "format");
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
        host.Runner.On("dotnet", "format whitespace", 2, @"D:\Contoso\src\Shared\Dtos\ProductDto.cs(12,1): error WHITESPACE: Fix whitespace formatting. [D:\Contoso\Contoso.slnx]");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("check", "--project", project, "--no-api"), host.Output);

        StringAssert.Contains(host.FlatOutput, "1 file needs formatting");
        StringAssert.Contains(host.FlatOutput, "ProductDto.cs");
        StringAssert.Contains(host.FlatOutput, "bit check --fix formats them.");
        StringAssert.Contains(host.FlatOutput, "No test covers the change");
    }

    [TestMethod]
    public async Task Check_Should_RunTheTestsItIsGivenAndReportTheFailingOnes()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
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
    public async Task Check_Should_SkipATestProjectWhoseTestsTheFilterLeavesOut()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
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
        var check = new ProjectCheck(host.Services, ProjectContext.At(project, "Contoso"));
        var tests = check.TestProjects();

        var related = check.RelatedTests(tests, [
            Path.Combine(project, "src", "Client", "Contoso.Client.Core", "Components", "Pages", "ProductsPage.razor.cs"),
            Path.Combine(project, "src", "Server", "Contoso.Server.Api", "Program.cs")
        ]);

        Assert.AreEqual("Contoso.Tests.csproj", Path.GetFileName(tests.Single()), "The end-to-end tests and the ones under src/Internal aren't run.");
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
}
