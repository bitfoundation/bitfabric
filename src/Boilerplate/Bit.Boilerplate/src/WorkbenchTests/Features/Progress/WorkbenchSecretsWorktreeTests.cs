using Bunit;
using Bit.Bcrdt;
using Microsoft.Extensions.Logging.Abstractions;
using TestContext = Microsoft.VisualStudio.TestTools.UnitTesting.TestContext;

namespace Boilerplate.WorkbenchTests.Features.Progress;

/// <summary>
/// One Workbench serves every worktree of a clone, so a user secret goes to the project in the worktree of the task that asks for
/// it, whichever worktree the Workbench runs from. Not in parallel: the project folder is one for the whole process.
/// </summary>
[TestClass, TestCategory("UnitTest"), DoNotParallelize]
public class WorkbenchSecretsWorktreeTests
{
    private const string Project = "src/Server/MyApp.Payments";

    private readonly string root = Path.Combine(Path.GetTempPath(), $"wb-worktrees-{Guid.NewGuid():N}");
    private string? projectBefore;

    public TestContext TestContext { get; set; } = default!;

    [TestInitialize]
    public void Initialize() => projectBefore = WorkbenchFolders.Project;

    [TestCleanup]
    public void Cleanup()
    {
        WorkbenchFolders.Project = projectBefore;

        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private string Folder(params string[] parts) => Directory.CreateDirectory(Path.Combine([root, .. parts])).FullName;

    /// <summary>Records what dotnet would have been run with.</summary>
    private sealed class RecordingSecrets() : WorkbenchSecrets(NullLogger<WorkbenchSecrets>.Instance)
    {
        public List<(string Tool, string[] Arguments)> Calls { get; } = [];

        protected override Task<string?> RunTool(string tool, IReadOnlyList<string> arguments, string input, CancellationToken cancellationToken)
        {
            Calls.Add((tool, [.. arguments]));
            return Task.FromResult<string?>(null);
        }
    }

    /// <summary>Stores the secret a task that works in the folder asks for, from the Workbench of MyApp's main worktree.</summary>
    private async Task<(string? Problem, RecordingSecrets Secrets)> Store(string workingTree)
    {
        var secrets = new RecordingSecrets();

        await using var ctx = WorkbenchBunit.Create(configureServices: services => services.Replace(ServiceDescriptor.Singleton<WorkbenchSecrets>(secrets)));

        var session = ctx.Services.GetRequiredService<WorkbenchReviewSession>();
        await session.Open("Sarah");

        var document = ctx.Services.GetRequiredService<IBcrdtCollaborationService>().OpenDocuments.Single(d => d.Id == WorkbenchReviewDocument.Id);

        document.Transact(_ => WorkbenchProgressDocument.Create(document.GetMap(WorkbenchProgressDocument.MapName), "t", "Claude Code",
            new(null, "Payments", null, null, null, null, null, [new("key", "The key?", null, null, null, null, Secret: new("user-secrets", "Payments:Key", null, Project))], null) { WorkingTree = workingTree }), null);

        var task = session.Tasks.Single();

        Folder("MyApp", ".git");
        WorkbenchFolders.Project = Folder("MyApp", "src", "Workbench");

        return (await session.StoreSecret(task, task.Asks.Single(), "sk_1", "Sarah", TestContext.CancellationToken), secrets);
    }

    [TestMethod]
    public async Task AUserSecret_Should_GoToTheProjectInTheTasksOwnWorktree()
    {
        var gitDir = Folder("MyApp", ".git", "worktrees", "payments");
        await File.WriteAllTextAsync(Path.Combine(gitDir, "commondir"), "../..\n", TestContext.CancellationToken);
        var worktree = Folder("MyApp-payments");
        await File.WriteAllTextAsync(Path.Combine(worktree, ".git"), $"gitdir: {gitDir}\n", TestContext.CancellationToken);
        var project = Folder("MyApp-payments", "src", "Server", "MyApp.Payments");

        var (problem, secrets) = await Store(worktree);

        Assert.IsNull(problem);
        Assert.AreSequenceEqual(new[] { "user-secrets", "set", "--project", project }, secrets.Calls.Single().Arguments);
    }

    [TestMethod]
    public async Task AFolderOfAnotherClone_Should_TakeNoUserSecret()
    {
        Folder("Other", ".git");
        Folder("Other", "src", "Server", "MyApp.Payments");

        var (problem, secrets) = await Store(Path.Combine(root, "Other"));

        Assert.IsNotNull(problem);
        Assert.IsEmpty(secrets.Calls);
    }
}
