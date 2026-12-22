using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Boilerplate.WorkbenchTests.Features.Hosting;

/// <summary>
/// bit CLI finds every Workbench running from a project, for bit's VS Code extension, by the file each writes once Kestrel
/// holds its port and deletes when it stops, never by trying ports. Not in parallel: the project folder is one for the whole
/// process.
/// </summary>
[TestClass, TestCategory("UnitTest"), DoNotParallelize]
public class WorkbenchRegistrationTests
{
    public TestContext TestContext { get; set; } = default!;

    private readonly string root = Path.Combine(Path.GetTempPath(), $"wb-registration-{Guid.NewGuid():N}");
    private readonly CancellationTokenSource started = new();
    private string? projectBefore;
    private string registrationsBefore = default!;

    private string Registrations => Path.Combine(root, ".bitplatform", "workbenches");

    [TestInitialize]
    public void Initialize()
    {
        (projectBefore, registrationsBefore) = (WorkbenchFolders.Project, WorkbenchFolders.Registrations);
        WorkbenchFolders.Registrations = Registrations;
    }

    [TestCleanup]
    public void Cleanup()
    {
        (WorkbenchFolders.Project, WorkbenchFolders.Registrations) = (projectBefore, registrationsBefore);
        started.Dispose();

        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private string Folder(params string[] parts)
    {
        var folder = Path.Combine([root, .. parts]);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string Slashes(string path) => path.Replace('\\', '/');

    /// <summary>A Workbench project in the worktree "bookings" of the clone "your-app".</summary>
    private void InAWorktree()
    {
        Folder("your-app", ".git");
        var gitDir = Folder("your-app", ".git", "worktrees", "bookings");
        File.WriteAllText(Path.Combine(gitDir, "commondir"), "../..\n");
        Folder("your-app.Worktrees", "bookings");
        File.WriteAllText(Path.Combine(root, "your-app.Worktrees", "bookings", ".git"), $"gitdir: {gitDir}\n");

        WorkbenchFolders.Project = Folder("your-app.Worktrees", "bookings", "src", "Workbench");
    }

    /// <summary>The registration of a Workbench Kestrel serves on the port, started; it writes its file once <see cref="started"/> is cancelled, as the host does once the server listens.</summary>
    private async Task<WorkbenchRegistration> Start(int port)
    {
        var addresses = new ServerAddressesFeature();
        addresses.Addresses.Add($"http://localhost:{port}");

        var features = new FeatureCollection();
        features.Set<IServerAddressesFeature>(addresses);

        var server = A.Fake<IServer>();
        A.CallTo(() => server.Features).Returns(features);

        var lifetime = A.Fake<IHostApplicationLifetime>();
        A.CallTo(() => lifetime.ApplicationStarted).Returns(started.Token);

        var registration = new WorkbenchRegistration(server, lifetime, NullLogger<WorkbenchRegistration>.Instance);
        await registration.StartAsync(TestContext.CancellationToken);
        return registration;
    }

    [TestMethod]
    public async Task AWorkbenchInAWorktree_Should_SayWhereItRunsFromWhileItRuns()
    {
        InAWorktree();

        var registration = await Start(6031);
        var path = Path.Combine(Registrations, "6031.json");

        Assert.IsFalse(File.Exists(path), "Nothing is written before Kestrel holds the port.");

        started.Cancel();

        var file = JsonNode.Parse(File.ReadAllText(path))!.AsObject();

        Assert.AreSequenceEqual(new[] { "port", "url", "processId", "startedAt", "gitCommonDir", "workingTree", "project" }, file.Select(property => property.Key).ToArray(), SequenceOrder.InAnyOrder);
        Assert.AreEqual(6031, (int)file["port"]!);
        Assert.AreEqual("http://localhost:6031", (string?)file["url"]);
        Assert.AreEqual(Environment.ProcessId, (int)file["processId"]!);
        Assert.IsTrue(DateTimeOffset.TryParseExact((string?)file["startedAt"], "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at));
        Assert.IsLessThan(TimeSpan.FromMinutes(1), (DateTimeOffset.UtcNow - at).Duration());
        Assert.AreEqual(Slashes(Path.Combine(root, "your-app", ".git")), (string?)file["gitCommonDir"], "The folder every worktree of the clone shares.");
        Assert.AreEqual(Slashes(Path.Combine(root, "your-app.Worktrees", "bookings")), (string?)file["workingTree"]);
        Assert.AreEqual(Slashes(Path.Combine(root, "your-app.Worktrees", "bookings", "src", "Workbench")), (string?)file["project"]);
        Assert.AreSequenceEqual(new[] { path }, Directory.GetFiles(Registrations), "The file written next to it was moved into place.");

        await registration.StopAsync(TestContext.CancellationToken);

        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public async Task AFileAnotherProcessWroteSince_Should_StayWhenTheWorkbenchStops()
    {
        InAWorktree();

        var registration = await Start(6032);
        started.Cancel();

        var path = Path.Combine(Registrations, "6032.json");
        var file = JsonNode.Parse(File.ReadAllText(path))!;
        file["processId"] = Environment.ProcessId + 1;
        File.WriteAllText(path, file.ToJsonString());

        await registration.StopAsync(TestContext.CancellationToken);

        Assert.IsTrue(File.Exists(path), "The Workbench that restarted on the port keeps its file.");
    }

    [TestMethod]
    public async Task AWorkbenchOutsideGit_Should_WriteNothing()
    {
        WorkbenchFolders.Project = Folder("Plain", "src", "Workbench");

        var registration = await Start(6033);
        started.Cancel();
        await registration.StopAsync(TestContext.CancellationToken);

        Assert.IsFalse(Directory.Exists(Registrations));
    }

    [TestMethod]
    public async Task AFileItCannotWrite_Should_NotStopTheWorkbench()
    {
        InAWorktree();
        File.WriteAllText(Path.Combine(Folder(".bitplatform"), "workbenches"), "a file where the folder goes");

        var registration = await Start(6034);
        started.Cancel();
        await registration.StopAsync(TestContext.CancellationToken);

        Assert.IsTrue(File.Exists(Registrations));
    }
}
