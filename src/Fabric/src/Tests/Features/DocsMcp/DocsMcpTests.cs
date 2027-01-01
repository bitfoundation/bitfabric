using System.Collections.Concurrent;
using Bit.Fabric.Server.Api.Features.DocsMcp;
using Bit.Fabric.Server.Api.Features.DocsMcp.CodeIndex;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using FluentEmail.Core;
using FluentEmail.Core.Interfaces;
using FluentEmail.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Bit.Fabric.Tests.Features.DocsMcp;

/// <summary>
/// bit Fabric's public MCP server at /public-mcp, called over HTTP the way a coding agent calls it, with every
/// server it reaches stood in by <see cref="FakeBitPlatform"/>; and the same tools as the in-app assistant calls them.
/// </summary>
[TestClass]
public partial class DocsMcpTests
{
    private const string TeamAddress = "team@bitplatform.test";

    [TestMethod]
    public async Task TheTools_Should_BeListed_EveryLibrarysOnRequest()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);

        Assert.AreEqual("bitfabric-public", mcp.ServerInfo!.Name);

        var tools = (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).ToDictionary(tool => tool.Name);

        string[] listed = ["SendBitPlatformFeedback", "GetBitFabricReleases", "SearchBitBlazorUI", "SearchButil", "FindBitPlatformSymbols", "SearchBitPlatformCode",
                           "GetBitPlatformSymbolSource", "microsoft_docs_search", "AskGitHubRepository"];
        Assert.IsEmpty(listed.Except(tools.Keys), $"Listed: {string.Join(", ", tools.Keys)}");
        Assert.DoesNotContain("SearchBmage", tools.Keys, "Every other library's tools are listed on request.");
        Assert.DoesNotContain("read_wiki_structure", tools.Keys, "Only DeepWiki's question tool is exposed, under a name of its own.");
        Assert.DoesNotContain(name => name is "GetProjects" or "GetAppPages", tools.Keys, "The chatbot's tools stay on /mcp.");

        Assert.IsFalse(tools["SendBitPlatformFeedback"].ProtocolTool.Annotations!.ReadOnlyHint, "Feedback reaches people.");
        Assert.IsTrue(tools.Values.Where(tool => tool.Name is not "SendBitPlatformFeedback").All(tool => tool.ProtocolTool.Annotations?.ReadOnlyHint is true), "Everything else only reads.");

        await using var everyLibrary = await Connect(server, "libraries=all");

        var all = (await everyLibrary.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).Select(tool => tool.Name).ToArray();
        Assert.Contains("SearchBmage", all);
        Assert.Contains("SearchBheadless", all);
        Assert.Contains("SearchBitBlazorUI", all);
    }

    /// <summary>
    /// Every tool states the MCP spec's five tool annotations, whatever its own server says (here: nothing, as DeepWiki
    /// and codebase-memory leave them out), so the project's AI client settings run them without asking, apart from the
    /// feedback, which reaches people. A renamed tool takes a title of its own, as its server's spells out its old name.
    /// </summary>
    [TestMethod]
    public async Task EveryTool_Should_StateItsAnnotations()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server, "libraries=all");

        var tools = (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).ToDictionary(tool => tool.Name);

        foreach (var tool in tools.Values)
        {
            var annotations = tool.ProtocolTool.Annotations;

            Assert.IsNotNull(annotations, $"{tool.Name} has no annotations, so a client has to assume it might change something.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(annotations.Title), $"{tool.Name} has no title.");
            Assert.IsNotNull(annotations.DestructiveHint, $"{tool.Name} doesn't say whether it is destructive.");
            Assert.IsNotNull(annotations.IdempotentHint, $"{tool.Name} doesn't say whether it is idempotent.");
            Assert.IsNotNull(annotations.OpenWorldHint, $"{tool.Name} doesn't say whether it reaches an open world.");
            Assert.AreEqual(tool.Name is not "SendBitPlatformFeedback", annotations.ReadOnlyHint, $"{tool.Name}: only the feedback changes something.");

            if (annotations.ReadOnlyHint is true)
            {
                Assert.IsFalse(annotations.DestructiveHint, $"{tool.Name} only reads, so it destroys nothing.");
                Assert.IsTrue(annotations.IdempotentHint, $"{tool.Name} only reads, so calling it again changes nothing.");
            }
        }

        Assert.AreEqual("Ask about a GitHub repository", tools["AskGitHubRepository"].ProtocolTool.Annotations!.Title);
        Assert.AreEqual("Find bit platform symbols", tools["FindBitPlatformSymbols"].ProtocolTool.Annotations!.Title);
        Assert.IsTrue(tools["AskGitHubRepository"].ProtocolTool.Annotations!.OpenWorldHint, "DeepWiki answers about any public repository.");
        Assert.IsFalse(tools["SearchBmage"].ProtocolTool.Annotations!.OpenWorldHint, "A library's server answers from its own build.");
        Assert.IsFalse(tools["FindBitPlatformSymbols"].ProtocolTool.Annotations!.OpenWorldHint, "The index holds bit platform's own code.");
    }

    [TestMethod]
    public async Task EveryTool_Should_Answer()
    {
        await using var platform = new FakeBitPlatform();
        var sender = new CapturingSender();
        await using var server = await StartServer(platform, sender);
        await using var mcp = await Connect(server, "libraries=all&project=a-project");

        Assert.AreEqual("BlazorUI on BitDataGrid.", await Call(mcp, "SearchBitBlazorUI", new() { ["query"] = "BitDataGrid" }));
        Assert.StartsWith(FakeBitPlatform.BmageAnswer, await Call(mcp, "SearchBmage", new() { ["query"] = "crop" }));
        Assert.AreEqual("The resize recipe of Bmage.", await Call(mcp, "GetBmageRecipe", new() { ["recipe"] = "resize" }));
        Assert.AreEqual("Microsoft Learn on Blazor.", await Call(mcp, "microsoft_docs_search", new() { ["query"] = "Blazor" }));
        Assert.AreEqual("riok/mapperly answers How?.", await Call(mcp, "AskGitHubRepository", new() { ["repoName"] = "riok/mapperly", ["question"] = "How?" }));

        var releases = await Call(mcp, "GetBitFabricReleases", new() { ["version"] = "10.6.0" });
        Assert.StartsWith($"10.6.0 is behind: {ReleaseNotesCatalog.All.Length} newer versions with release notes, the newest being {ReleaseNotesCatalog.Newest.Version}", releases);
        Assert.Contains(ReleaseNotesCatalog.Newest.Highlights.First().Title.En, releases);

        Assert.AreEqual("The report reached the bit platform team. Tell the user it was sent.",
            await Call(mcp, "SendBitPlatformFeedback", new() { ["title"] = "BitDropdown loses its selection", ["report"] = "Scroll a virtualized list, then pick." }));

        var email = sender.Sent.Single();
        Assert.AreEqual(TeamAddress, email.Data.ToAddresses.Single().EmailAddress);
        Assert.Contains("BitDropdown loses its selection", email.Data.Subject);
        Assert.Contains("Project: a-project", email.Data.Body, "Stamped with the project the agent connected for.");
        Assert.Contains("Scroll a virtualized list, then pick.", email.Data.Body);
        Assert.IsFalse(email.Data.IsHtml, "Nothing an agent writes renders.");

        var refused = await mcp.CallToolAsync("SendBitPlatformFeedback", new Dictionary<string, object?> { ["title"] = "No report" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(refused.IsError);
        Assert.HasCount(1, sender.Sent, "A report without its text isn't sent.");
    }

    /// <summary>A report the mail server doesn't take is said not to have been sent, with where else it can go; and an address sends five an hour.</summary>
    [TestMethod]
    public async Task AReportThatCannotBeSent_Should_SayWhereElseItCanGo()
    {
        await using var platform = new FakeBitPlatform();
        var sender = A.Fake<ISender>();
        A.CallTo(() => sender.SendAsync(A<IFluentEmail>._, A<CancellationToken?>._)).ThrowsAsync(new IOException("The mail server is down."));
        await using var server = await StartServer(platform, sender);
        await using var mcp = await Connect(server);

        async Task<string> Report()
        {
            var refused = await mcp.CallToolAsync("SendBitPlatformFeedback", new Dictionary<string, object?> { ["title"] = "BitDropdown loses its selection", ["report"] = "Scroll, then pick." }, cancellationToken: TestContext.CancellationToken);
            Assert.IsTrue(refused.IsError);
            return Text(refused);
        }

        for (var report = 0; report < 5; report++)
        {
            Assert.AreEqual("The report could not be delivered to the team. Open an issue on https://github.com/bitfoundation/bitplatform/issues instead.", await Report());
        }

        Assert.Contains("an hour", await Report());
        A.CallTo(() => sender.SendAsync(A<IFluentEmail>._, A<CancellationToken?>._)).MustHaveHappened(5, Times.Exactly);
    }

    /// <summary>A home or an office holds a whole IPv6 /64, so its addresses share the five reports an hour.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task Reports_Should_BeCounted_ByTheNetworkTheyComeFrom()
    {
        var sender = new CapturingSender();
        var services = new ServiceCollection().AddSingleton<ISender>(sender);
        services.AddFluentEmail("app@bitplatform.test");
        await using var requestServices = services.BuildServiceProvider();

        using var feedback = new DocsMcpFeedbackTool(Microsoft.Extensions.Options.Options.Create(new Server.Api.ServerApiSettings { DocsMcp = new() { FeedbackEmailAddress = TeamAddress } }), NullLogger<DocsMcpFeedbackTool>.Instance);

        async Task<string> ReportFrom(string address)
        {
            var connection = DocsMcpConnection.Of(new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(address) } });
            var arguments = new Dictionary<string, JsonElement> { ["title"] = JsonSerializer.SerializeToElement("BitDropdown loses its selection"), ["report"] = JsonSerializer.SerializeToElement("Scroll, then pick.") };

            return Text(await feedback.Call(new() { Name = "SendBitPlatformFeedback", Arguments = arguments }, connection, requestServices, TestContext.CancellationToken));
        }

        for (var report = 0; report < 5; report++)
        {
            Assert.Contains("reached the bit platform team", await ReportFrom(report % 2 is 0 ? "2001:db8:0:1::1" : "2001:db8:0:1:ffff:ffff:ffff:ffff"));
        }

        Assert.Contains("Too many reports", await ReportFrom("2001:db8:0:1:ffff:ffff:ffff:ffff"));
        Assert.Contains("reached the bit platform team", await ReportFrom("2001:db8:0:2::1"), "Another network has five of its own.");
        Assert.HasCount(6, sender.Sent);
    }

    /// <summary>
    /// One tool for bit platform's one version line (bitfabric-internal/specs/home-page.md, "The release notes"): every
    /// version with release notes newer than the project's counts, prereleases included, newest first, each with its
    /// highlights from the source bitfabric.co's release notes api reads, its page and its full notes on GitHub. A version may
    /// be passed as its tag; without one, the tool lists the versions with the newest one's highlights. It only reads.
    /// </summary>
    [TestMethod]
    public async Task TheReleasesTool_Should_CountEveryNewerVersion_WithWhatEachBrings()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);

        var tool = (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).Single(tool => tool.Name is "GetBitFabricReleases").ProtocolTool;
        Assert.IsTrue(tool.Annotations!.ReadOnlyHint);
        Assert.IsFalse(tool.Annotations.OpenWorldHint, "It answers from bit Fabric's own release notes, not from GitHub.");

        var newest = ReleaseNotesCatalog.Newest;
        var newestName = newest.IsPrerelease ? $"{newest.Version} (a prerelease)" : newest.Version;
        var oldest = ReleaseNotesCatalog.All[^1];

        var behind = await Call(mcp, "GetBitFabricReleases", new() { ["version"] = "11.0.0-pre-22" });
        Assert.StartsWith($"11.0.0-pre-22 is behind: {ReleaseNotesCatalog.All.Length} newer versions with release notes, the newest being {newest.Version}", behind);
        Assert.Contains("# 11.0.0, released 2026-12-02: https://bitfabric.co/en-US/releases/11.0.0\nFull release notes: https://github.com/bitfoundation/bitfabric/releases/tag/v-11.0.0\n\n### Starting and building\n\n- **See every page before it's built**: ", behind);
        Assert.Contains("# 11.0.0-pre-26 (a prerelease), released 2026-11-30: https://bitfabric.co/en-US/releases/11.0.0-pre-26", behind, "Prereleases count.");
        Assert.IsLessThan(behind.IndexOf("# 11.0.0-pre-26", StringComparison.Ordinal), behind.IndexOf("# 11.0.0,", StringComparison.Ordinal), "Newest first.");

        // Only the versions newer than the project's, which may be passed as its tag
        var onPrerelease = await Call(mcp, "GetBitFabricReleases", new() { ["version"] = $"v-{oldest.Version.ToUpperInvariant()}" });
        Assert.StartsWith($"v-{oldest.Version.ToUpperInvariant()} is behind: {ReleaseNotesCatalog.All.Length - 1} newer versions with release notes", onPrerelease);
        Assert.DoesNotContain($"# {oldest.Version} (a prerelease)", onPrerelease);

        // On the newest version: up to date, with what that version brought
        var upToDate = await Call(mcp, "GetBitFabricReleases", new() { ["version"] = newest.Version });
        Assert.StartsWith($"{newest.Version} is up to date: the newest version is {newest.Version}", upToDate);
        Assert.Contains(newest.Highlights.First().Title.En, upToDate);

        // A version without release notes, as it is newer than every one listed
        var next = $"{int.Parse(newest.Version.Split('.')[0], CultureInfo.InvariantCulture) + 1}.0.0-pre-01";
        Assert.AreEqual($"{next} is up to date: the newest version is {newestName}, released {newest.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.", await Call(mcp, "GetBitFabricReleases", new() { ["version"] = next }));

        // Without a version: the list, then the newest one's highlights
        var list = await Call(mcp, "GetBitFabricReleases");
        Assert.StartsWith($"The versions with release notes, newest first:\n- {newestName}, released {newest.ReleasedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}: https://bitfabric.co/en-US/releases/{newest.Version}\n", list);
        Assert.Contains("- 11.0.0-pre-26 (a prerelease), released 2026-11-30: https://bitfabric.co/en-US/releases/11.0.0-pre-26\n", list);
        Assert.Contains($"# {newestName}, released", list);

        // In Persian
        var persian = await Call(mcp, "GetBitFabricReleases", new() { ["version"] = "11.0.0-pre-26", ["language"] = "fa" });
        Assert.Contains("https://bitfabric.co/fa-IR/releases/11.0.0", persian);
        Assert.Contains("### شروع و ساختن", persian);

        var refused = await mcp.CallToolAsync("GetBitFabricReleases", new Dictionary<string, object?> { ["version"] = "11.0" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(refused.IsError);
        Assert.StartsWith("11.0 is not a bit platform version", Text(refused));
    }

    /// <summary>
    /// The source code tools read the newest tag of bitplatform, a prerelease included, with the template from bitfabric's
    /// tag of the same name. A newer tag replaces it once it is indexed, deleting the sources of the one it replaced; one
    /// bitfabric hasn't tagged yet leaves the one served answering, with nothing downloaded, until it does.
    /// </summary>
    [TestMethod]
    public async Task TheSourceCodeTools_Should_ReadTheNewestTag()
    {
        var dataDirectory = Directory.CreateTempSubdirectory("docs-mcp-");

        try
        {
            Directory.CreateDirectory(Path.Combine(dataDirectory.FullName, "cli", "0.12.0"));

            await using var platform = new FakeBitPlatform();
            AddArchives(platform, "v-11.0.0-pre-24");

            // Indexing is codebase-memory's own: what is under test is which tag gets indexed and served.
            var codebaseMemory = A.Fake<CodebaseMemoryCli>(options => options.WithArgumentsForConstructor([A.Fake<IHttpClientFactory>(), Microsoft.Extensions.Options.Options.Create(new Server.Api.ServerApiSettings()), NullLogger<CodebaseMemoryCli>.Instance]));
            A.CallTo(() => codebaseMemory.EnsureInstalled(A<CancellationToken>._)).Returns((string?)null);
            // It holds what it indexed, and the indexes of releases an earlier run of the server read.
            var indexed = new ConcurrentDictionary<string, bool>([new("project-v-10.7.0", true), new("project-v-10.6.2", true)]);
            A.CallTo(() => codebaseMemory.Index(A<string>._, A<CancellationToken>._)).ReturnsLazily((string sourcesPath, CancellationToken _) =>
            {
                var project = $"project-{Path.GetFileName(sourcesPath)}";
                indexed[project] = true;
                return (string?)project;
            });
            // Each pass that ends with a tag served lists them.
            var passes = 0;
            A.CallTo(() => codebaseMemory.ListProjects(A<CancellationToken>._)).ReturnsLazily(() =>
            {
                Interlocked.Increment(ref passes);
                return (string[]?)[.. indexed.Keys];
            });
            A.CallTo(() => codebaseMemory.DeleteProject(A<string>._, A<CancellationToken>._)).ReturnsLazily((string project, CancellationToken cancellationToken) => indexed.TryRemove(project, out _));

            await using var server = await StartServer(platform, configureServices: services =>
            {
                services.Replace(ServiceDescriptor.Singleton(codebaseMemory));
            }, configure: configuration =>
            {
                configuration["DocsMcp:CodeIndex:DataDirectoryPath"] = dataDirectory.FullName;
                configuration["DocsMcp:CodeIndex:RefreshInterval"] = "00:00:00.100";
            });

            var versions = server.ApiApp.Services.GetRequiredService<DocsMcpVersions>();
            var sourcesDirectory = Path.Combine(dataDirectory.FullName, "sources");
            var earlierProgram = Path.Combine(dataDirectory.FullName, "cli", "0.12.0");
            var preSources = Path.Combine(sourcesDirectory, "v-11.0.0-pre-24");

            await Until(() => versions.Served is not null);
            Assert.AreEqual("11.0.0-pre-24", versions.Served!.Name, "The newest tag is a prerelease, which has no GitHub release.");
            Assert.AreEqual("project-v-11.0.0-pre-24", versions.Served.CodebaseMemoryProject);
            await Until(() => indexed.Count is 1);
            await Until(() => Directory.Exists(earlierProgram) is false);
            Assert.AreSequenceEqual(new[] { "project-v-11.0.0-pre-24" }, indexed.Keys.ToArray(), "The indexes of the releases read before are deleted.");
            Assert.AreEqual("// The template of 11.0.0-pre-24", File.ReadAllText(Path.Combine(preSources, "src/Templates/Boilerplate/Bit.Boilerplate/src/Program.cs")));

            await using (var mcp = await Connect(server))
            {
                Assert.Contains("Its source code tools read 11.0.0-pre-24, the newest bit platform tag indexed so far.", mcp.ServerInstructions!);
            }

            // 11.0.0 is tagged in both repositories.
            AddArchives(platform, "v-11.0.0");
            platform.Tags.Enqueue("v-11.0.0");

            await Until(() => versions.Served?.Name is "11.0.0" && Directory.Exists(preSources) is false && indexed.ContainsKey("project-v-11.0.0-pre-24") is false);
            Assert.IsFalse(File.Exists($"{preSources}.extracted"), "Nothing of the tag it replaced is left behind.");
            Assert.AreSequenceEqual(new[] { "project-v-11.0.0" }, indexed.Keys.ToArray(), "Nor its index.");
            Assert.AreSequenceEqual(new[] { "v-11.0.0" }, Directory.EnumerateDirectories(sourcesDirectory).Select(Path.GetFileName).ToArray());

            await using (var mcp = await Connect(server))
            {
                Assert.Contains("Its source code tools read 11.0.0, the newest bit platform tag indexed so far.", mcp.ServerInstructions!);
            }

            using (var served = JsonDocument.Parse(await server.CreateRawHttpClient().GetStringAsync(new Uri(server.ApiAppAddress, "public-mcp/versions"), TestContext.CancellationToken)))
            {
                Assert.AreEqual("11.0.0", served.RootElement.GetProperty("latest").GetString());
                Assert.AreEqual(1, served.RootElement.GetProperty("versions").GetArrayLength());
            }

            // Tagged in bitplatform but not yet in bitfabric: left alone until bitfabric tags it too.
            var archivesRead = platform.Requested.Count(host => host is "codeload.github.com");
            var tagsRead = platform.Requested.Count(host => host is "api.github.com");
            platform.Tags.Enqueue("v-11.0.1-pre-01");

            await Until(() => platform.Requested.Count(host => host is "api.github.com") >= tagsRead + 2);
            var passesBefore = Volatile.Read(ref passes);
            await Until(() => Volatile.Read(ref passes) > passesBefore);
            Assert.AreEqual("11.0.0", versions.Served!.Name);
            Assert.AreEqual(archivesRead, platform.Requested.Count(host => host is "codeload.github.com"), "Nothing of it is downloaded yet.");

            AddArchives(platform, "v-11.0.1-pre-01");

            await Until(() => versions.Served?.Name is "11.0.1-pre-01");
            Assert.AreEqual(archivesRead + 2, platform.Requested.Count(host => host is "codeload.github.com"), "Each of its archives is downloaded once.");

            // GitHub can't be read: the version served goes on answering.
            platform.Down["api.github.com"] = true;
            tagsRead = platform.RequestsTo("api.github.com");

            await Until(() => platform.RequestsTo("api.github.com") > tagsRead);
            Assert.AreEqual("11.0.1-pre-01", versions.Served!.Name);
        }
        finally
        {
            dataDirectory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// A tag's sources come from GitHub's archives of it: the project template from bitfabric's, at the path the template's
    /// scaffold-entity skill narrows its searches to, and from bitplatform's the websites, the build time projects and the
    /// libraries with no MCP server of their own. Nothing else of either repository, nor a file that would land outside the
    /// tag's folder.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ATag_Should_BeExtracted_WithTheTemplate()
    {
        await using var platform = new FakeBitPlatform();
        platform.Archives["bitplatform/v-11.0.0-pre-24"] = new()
        {
            ["src/Websites/Platform/Startup.cs"] = "class Startup { }",
            ["src/Utilities/Bmail/Bit.Bmail/BmailAddress.cs"] = "class BmailAddress { }",
            ["src/Utilities/BevTools/README.md"] = "BevTools",
            ["src/Utilities/Bmage/Bit.Bmage/BmageEditor.cs"] = "class BmageEditor { }",
            ["src/BlazorUI/Bit.BlazorUI/BitButton.cs"] = "class BitButton { }",
            ["src/Websites/../../../outside.cs"] = "class Outside { }"
        };
        platform.Archives["bitfabric/v-11.0.0-pre-24"] = new()
        {
            ["src/Boilerplate/Bit.Boilerplate/src/Program.cs"] = "// The template of 11.0.0-pre-24",
            ["src/Cli/Program.cs"] = "// bit CLI",
            ["src/Fabric/src/Server/Program.cs"] = "// bit Fabric"
        };
        platform.Archives["bitplatform/v-11.0.0"] = platform.Archives["bitplatform/v-11.0.0-pre-24"];

        var sources = new BitPlatformSources(HttpClientFactoryOf(platform), NullLogger<BitPlatformSources>.Instance);
        var directory = Directory.CreateTempSubdirectory("docs-mcp-sources-");

        try
        {
            var extracted = Path.Combine(directory.FullName, "v-11.0.0-pre-24");
            Assert.IsTrue(await sources.Ensure(Tag("v-11.0.0-pre-24"), extracted, TestContext.CancellationToken));
            Assert.AreSequenceEqual(new[] { "src/Templates/Boilerplate/Bit.Boilerplate/src/Program.cs", "src/Utilities/BevTools/README.md", "src/Utilities/Bmail/Bit.Bmail/BmailAddress.cs", "src/Websites/Platform/Startup.cs" }, FilesUnder(extracted));
            Assert.AreEqual("// The template of 11.0.0-pre-24", File.ReadAllText(Path.Combine(extracted, "src/Templates/Boilerplate/Bit.Boilerplate/src/Program.cs")));
            Assert.IsFalse(File.Exists(Path.Combine(directory.FullName, "outside.cs")));

            // Without its bitfabric tag yet, a tag is left for a later attempt rather than indexed without the template.
            Assert.IsFalse(await sources.Ensure(Tag("v-11.0.0"), Path.Combine(directory.FullName, "v-11.0.0"), TestContext.CancellationToken));
            Assert.IsFalse(File.Exists(Path.Combine(directory.FullName, "v-11.0.0.extracted")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>A tag counts once both repositories its sources come from have it: bitfabric tags a version after bitplatform does.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ATag_Should_Count_OnceBothRepositoriesHaveIt()
    {
        await using var platform = new FakeBitPlatform();
        AddArchives(platform, "v-11.0.0-pre-24");
        platform.Tags.Enqueue("v-11.0.0");

        var tags = new BitPlatformTags(HttpClientFactoryOf(platform));

        Assert.AreEqual("v-11.0.0-pre-24", (await tags.GetNewest(TestContext.CancellationToken)).Tag, "bitfabric hasn't tagged 11.0.0 yet.");

        AddArchives(platform, "v-11.0.0");

        Assert.AreEqual("v-11.0.0", (await tags.GetNewest(TestContext.CancellationToken)).Tag);
    }

    /// <summary>
    /// The command line installs itself from codebase-memory's GitHub release, the archive for this machine checked against
    /// the checksum the api's settings hold for it. One that doesn't match leaves nothing behind to run.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task TheCommandLine_Should_BeInstalled_OnlyAsPublished()
    {
        await using var platform = new FakeBitPlatform { ServesTamperedCli = true };
        var directory = Directory.CreateTempSubdirectory("docs-mcp-cli-");

        try
        {
            var settings = Microsoft.Extensions.Options.Options.Create(new Server.Api.ServerApiSettings { DocsMcp = new() { CodeIndex = new() { DataDirectoryPath = directory.FullName, CliChecksums = FakeBitPlatform.CliChecksums } } });

            var tampered = new CodebaseMemoryCli(HttpClientFactoryOf(platform), settings, NullLogger<CodebaseMemoryCli>.Instance);
            Assert.AreEqual("codebase-memory 0.13.0 could not be installed", await tampered.EnsureInstalled(TestContext.CancellationToken));
            Assert.IsNull(tampered.ExecutablePath);
            Assert.IsEmpty(Directory.EnumerateFiles(directory.FullName, "*", SearchOption.AllDirectories), "Nothing unchecked is kept, the download included.");

            platform.ServesTamperedCli = false;

            var installed = new CodebaseMemoryCli(HttpClientFactoryOf(platform), settings, NullLogger<CodebaseMemoryCli>.Instance);
            Assert.IsNull(await installed.EnsureInstalled(TestContext.CancellationToken));
            Assert.AreSequenceEqual(FakeBitPlatform.CliExecutable, File.ReadAllBytes(installed.ExecutablePath!));
            Assert.AreEqual(Path.Combine(directory.FullName, "cli", "0.13.0"), Path.GetDirectoryName(installed.ExecutablePath));

            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                Assert.IsTrue(File.GetUnixFileMode(installed.ExecutablePath!).HasFlag(UnixFileMode.UserExecute), "It is installed to run.");
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static BitPlatformTag Tag(string tag) => BitPlatformTag.TryParse(tag)!;

    /// <summary>GitHub's archives of <paramref name="tag"/> in both repositories, the template in bitfabric's.</summary>
    private static void AddArchives(FakeBitPlatform platform, string tag)
    {
        platform.Archives[$"bitplatform/{tag}"] = new() { ["src/Websites/Platform/Startup.cs"] = "class Startup { }" };
        platform.Archives[$"bitfabric/{tag}"] = new() { ["src/Boilerplate/Bit.Boilerplate/src/Program.cs"] = $"// The template of {Tag(tag).Name}" };
    }

    /// <summary>Waits for what the index and the proxy do in the background, half a minute at most.</summary>
    private Task Until(Func<bool> condition) => Until(() => Task.FromResult(condition()));

    private async Task Until(Func<Task<bool>> condition)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));

        while (await condition() is false)
        {
            await Task.Delay(100, deadline.Token);
        }
    }

    /// <summary>The system's clock, read <see cref="Ahead"/> of it. Its timers keep real time.</summary>
    private sealed class MovableClock : TimeProvider
    {
        public TimeSpan Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead;
    }

    private static string[] FilesUnder(string directory)
        => [.. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(directory, file).Replace(Path.DirectorySeparatorChar, '/')).Order(StringComparer.Ordinal)];

    /// <summary>For the parts that need no server: every client they create answers from <paramref name="platform"/>.</summary>
    private static IHttpClientFactory HttpClientFactoryOf(FakeBitPlatform platform)
    {
        var factory = A.Fake<IHttpClientFactory>();
        A.CallTo(() => factory.CreateClient(A<string>._)).ReturnsLazily(() => new HttpClient(new FakeBitPlatform.Handler(platform) { InnerHandler = new SocketsHttpHandler() }));
        return factory;
    }

    [TestMethod]
    public async Task AServerThatDoesNotAnswer_Should_LeaveTheOthersAnswering()
    {
        await using var platform = new FakeBitPlatform();
        platform.Down["butil.bitplatform.dev"] = true;
        platform.Down["mcp.deepwiki.com"] = true;

        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);

        var tools = (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).Select(tool => tool.Name).ToArray();
        Assert.DoesNotContain("SearchButil", tools);
        Assert.DoesNotContain("AskGitHubRepository", tools);
        Assert.Contains("SearchBitBlazorUI", tools, "One server down leaves the others' tools listed.");

        // A server that goes down after it was listed: the call says so rather than failing the session.
        platform.Down["blazorui.bitplatform.dev"] = true;

        var result = await mcp.CallToolAsync("SearchBitBlazorUI", new Dictionary<string, object?> { ["query"] = "BitButton" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(result.IsError);
        Assert.Contains("did not answer", Text(result));

        // Back up, the next call answers.
        platform.Down.TryRemove("blazorui.bitplatform.dev", out _);
        Assert.AreEqual("BlazorUI on BitButton.", await Call(mcp, "SearchBitBlazorUI", new() { ["query"] = "BitButton" }));
    }

    /// <summary>
    /// A list older than a quarter of an hour still answers while the servers are asked again: one that is slow by then holds
    /// up neither the list nor a call of another server's tool.
    /// </summary>
    [TestMethod]
    public async Task ASlowServer_Should_HoldUpNobody_OnceTheToolsAreListed()
    {
        await using var platform = new FakeBitPlatform();
        var clock = new MovableClock();
        await using var server = await StartServer(platform, clock: clock);
        await using var mcp = await Connect(server);
        Assert.Contains("SearchButil", await ToolNames(mcp));

        platform.Delays["butil.bitplatform.dev"] = Timeout.InfiniteTimeSpan;
        clock.Ahead = TimeSpan.FromMinutes(16);

        // Well under the time a server gets to list its tools.
        var patience = TimeSpan.FromSeconds(10);
        Assert.Contains("SearchButil", await ToolNames(mcp).WaitAsync(patience, TestContext.CancellationToken));
        Assert.AreEqual("BlazorUI on BitButton.", await Call(mcp, "SearchBitBlazorUI", new() { ["query"] = "BitButton" }).WaitAsync(patience, TestContext.CancellationToken));
    }

    /// <summary>An agent reads the list once a session, so a server that is down for a moment keeps its tools in it, and is asked again a minute later.</summary>
    [TestMethod]
    public async Task AServerThatCantBeListedAgain_Should_KeepItsTools_UntilItCan()
    {
        await using var platform = new FakeBitPlatform();
        var clock = new MovableClock();
        await using var server = await StartServer(platform, clock: clock);
        await using var mcp = await Connect(server);
        Assert.Contains("SearchButil", await ToolNames(mcp));

        var asked = platform.RequestsTo("butil.bitplatform.dev");
        platform.Down["butil.bitplatform.dev"] = true;
        clock.Ahead = TimeSpan.FromMinutes(16);
        await ToolNames(mcp);
        await Until(() => platform.RequestsTo("butil.bitplatform.dev") > asked);

        asked = platform.RequestsTo("butil.bitplatform.dev");
        await Until(async () =>
        {
            clock.Ahead += TimeSpan.FromSeconds(30);
            Assert.Contains("SearchButil", await ToolNames(mcp), "It answers again before most sessions end.");
            return platform.RequestsTo("butil.bitplatform.dev") > asked;
        });
    }

    /// <summary>Every caller shares one session per server, so a call that takes too long is told so and ends alone: the others on that server go on.</summary>
    [TestMethod]
    public async Task ACallThatTakesTooLong_Should_EndAlone()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);
        await ToolNames(mcp);

        var proxy = server.ApiApp.Services.GetRequiredService<DocsMcpProxy>();
        var asked = platform.RequestsTo("butil.bitplatform.dev");

        proxy.CallTimeout = TimeSpan.FromSeconds(1);
        platform.Delays["butil.bitplatform.dev"] = Timeout.InfiniteTimeSpan;
        var slow = mcp.CallToolAsync("SearchButil", new Dictionary<string, object?> { ["query"] = "everything" }, cancellationToken: TestContext.CancellationToken);
        await Until(() => platform.RequestsTo("butil.bitplatform.dev") > asked);

        proxy.CallTimeout = TimeSpan.FromMinutes(1);
        platform.Delays["butil.bitplatform.dev"] = TimeSpan.FromSeconds(2);
        var other = Call(mcp, "SearchButil", new() { ["query"] = "clipboard" });

        var ended = await slow;
        Assert.IsTrue(ended.IsError, $"It isn't asked again: {Text(ended)}");
        Assert.Contains("took too long", Text(ended));
        Assert.AreEqual("Butil on clipboard.", await other);
    }

    /// <summary>A session that ends under several calls is opened again once, and every one of them is answered on the new one.</summary>
    [TestMethod]
    public async Task ASessionThatEnds_Should_BeReplacedOnce_ForEveryCallOnIt()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);
        await ToolNames(mcp);

        for (var round = 0; round < 10; round++)
        {
            var asked = platform.RequestsTo("butil.bitplatform.dev");
            platform.Delays["butil.bitplatform.dev"] = TimeSpan.FromSeconds(1);
            platform.Down["butil.bitplatform.dev"] = true;

            var calls = Enumerable.Range(0, 5).Select(call => Call(mcp, "SearchButil", new() { ["query"] = $"{call}" })).ToArray();
            await Until(() => platform.RequestsTo("butil.bitplatform.dev") >= asked + calls.Length);

            platform.Down.Clear();
            platform.Delays.Clear();

            Assert.AreSequenceEqual(Enumerable.Range(0, 5).Select(call => $"Butil on {call}.").ToArray(), await Task.WhenAll(calls), $"Round {round}.");
        }
    }

    /// <summary>What a server says of the call itself, such as a wrong argument, reaches the caller, and its session goes on for the others.</summary>
    [TestMethod]
    public async Task AnErrorAServerAnswersWith_Should_ReachTheCaller()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server, "libraries=all");
        await ToolNames(mcp);

        var asked = platform.RequestsTo("bmage.bitplatform.dev");
        platform.Delays["bmage.bitplatform.dev"] = TimeSpan.FromSeconds(2);
        var other = Call(mcp, "SearchBmage", new() { ["query"] = "crop" });
        await Until(() => platform.RequestsTo("bmage.bitplatform.dev") > asked);
        platform.Delays.Clear();

        var result = await mcp.CallToolAsync("GetBmageRecipe", new Dictionary<string, object?> { ["recipe"] = "none" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(result.IsError);
        Assert.Contains("Bmage has no recipe named none.", Text(result));

        Assert.StartsWith(FakeBitPlatform.BmageAnswer, await other);
        Assert.AreEqual(asked + 2, platform.RequestsTo("bmage.bitplatform.dev"), "Neither is asked twice, and no session is opened for them.");
    }

    /// <summary>A version whose index gets ready while the first list is made is the one a call waiting for that list reads, and has its own tools listed next.</summary>
    [TestMethod]
    public async Task AVersionServedWhileTheToolsAreListed_Should_BeReadAndListed()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);

        platform.Delays["learn.microsoft.com"] = TimeSpan.FromSeconds(2);
        var waiting = mcp.CallToolAsync("FindBitPlatformSymbols", new Dictionary<string, object?> { ["query"] = "BitButton" }, cancellationToken: TestContext.CancellationToken);
        await Until(() => platform.RequestsTo("learn.microsoft.com") > 0);

        server.ApiApp.Services.GetRequiredService<DocsMcpVersions>().Serve(new(Tag("v-11.0.0"), Path.GetTempPath(), "project-v-11.0.0"));

        // This server has no index to run, so the call says that the index did not answer.
        Assert.DoesNotContain("not available", Text(await waiting));

        var asked = platform.RequestsTo("learn.microsoft.com");
        await ToolNames(mcp);
        await Until(() => platform.RequestsTo("learn.microsoft.com") > asked);
    }

    [TestMethod]
    public async Task TheSourceCodeTools_Should_SayWhy_WithoutAnIndex()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var mcp = await Connect(server);

        Assert.Contains("source code tools don't answer for now: this server has no source code index configured", mcp.ServerInstructions!);

        var result = await mcp.CallToolAsync("FindBitPlatformSymbols", new Dictionary<string, object?> { ["query"] = "BitButton" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(result.IsError);
        Assert.Contains("The source code index is not available: this server has no source code index configured", Text(result));

        using var versions = JsonDocument.Parse(await server.CreateRawHttpClient().GetStringAsync(new Uri(server.ApiAppAddress, "public-mcp/versions"), TestContext.CancellationToken));
        Assert.AreEqual(JsonValueKind.Null, versions.RootElement.GetProperty("latest").ValueKind);
        Assert.AreEqual(0, versions.RootElement.GetProperty("versions").GetArrayLength());
    }

    /// <summary>A release whose command line can't be installed - here a download that doesn't match its checksum - is said so.</summary>
    [TestMethod]
    public async Task TheSourceCodeTools_Should_SayWhy_WhenTheirCommandLineCantBeInstalled()
    {
        var dataDirectory = Directory.CreateTempSubdirectory("docs-mcp-");

        try
        {
            await using var platform = new FakeBitPlatform { ServesTamperedCli = true };
            await using var server = await StartServer(platform, configure: configuration => configuration["DocsMcp:CodeIndex:DataDirectoryPath"] = dataDirectory.FullName);

            var versions = server.ApiApp.Services.GetRequiredService<DocsMcpVersions>();

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(30));

            while (versions.Unavailable?.Contains("could not be installed") is not true)
            {
                await Task.Delay(100, deadline.Token);
            }

            await using var mcp = await Connect(server);

            var result = await mcp.CallToolAsync("SearchBitPlatformCode", new Dictionary<string, object?> { ["pattern"] = "BitButton" }, cancellationToken: TestContext.CancellationToken);
            Assert.IsTrue(result.IsError);
            Assert.Contains("codebase-memory 0.13.0 could not be installed", Text(result));

            Assert.AreEqual("BlazorUI on BitButton.", await Call(mcp, "SearchBitBlazorUI", new() { ["query"] = "BitButton" }), "Every other tool answers.");
            Assert.IsEmpty(Directory.EnumerateFiles(dataDirectory.FullName, "codebase-memory-mcp*", SearchOption.AllDirectories), "Nothing unchecked is left to run.");
        }
        finally
        {
            dataDirectory.Delete(recursive: true);
        }
    }

    /// <summary>A failed pass is tried again after a quarter of an hour, which is what an agent is told rather than that the index is still being built.</summary>
    [TestMethod]
    public async Task TheSourceCodeTools_Should_SayWhenToAskAgain_WhenGitHubCantBeRead()
    {
        var dataDirectory = Directory.CreateTempSubdirectory("docs-mcp-");

        try
        {
            await using var platform = new FakeBitPlatform();
            platform.Down["api.github.com"] = true;
            await using var server = await StartServer(platform, configure: configuration => configuration["DocsMcp:CodeIndex:DataDirectoryPath"] = dataDirectory.FullName);

            var versions = server.ApiApp.Services.GetRequiredService<DocsMcpVersions>();
            await Until(() => versions.Unavailable!.Contains("still being built") is false);

            Assert.EndsWith("retry in a quarter of an hour", versions.Unavailable!);
        }
        finally
        {
            dataDirectory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task TheProject_Should_ReachTheAccessCheck()
    {
        await using var platform = new FakeBitPlatform();
        var access = new RecordingAccess();
        await using var server = await StartServer(platform, configureServices: services => services.Replace(ServiceDescriptor.Scoped<IDocsMcpAccess>(_ => access)));

        await using (var licensed = await Connect(server, "project=licensed-project"))
        {
            var asked = access.Asked.Count;
            Assert.AreEqual("BlazorUI on BitButton.", await Call(licensed, "SearchBitBlazorUI", new() { ["query"] = "BitButton" }));
            Assert.HasCount(asked + 1, access.Asked, "Each request asks for the license once.");
        }

        Assert.Contains("licensed-project", access.Asked);

        await using var unlicensed = await Connect(server, $"project={RecordingAccess.UnlicensedProject}");

        Assert.EndsWith(RecordingAccess.Refusal, unlicensed.ServerInstructions!, "The agent learns why as it connects.");
        Assert.Contains("SearchBitBlazorUI", await ToolNames(unlicensed), "It still sees what its license brings.");

        await using var noProject = await Connect(server);
        Assert.AreSequenceEqual(new[] { PublicMcp.EvaluateToolName, PublicMcp.AskToolName }, await ToolNames(noProject), "An agent without a project gets the tools that answer it.");

        var refused = await unlicensed.CallToolAsync("SearchBitBlazorUI", new Dictionary<string, object?> { ["query"] = "BitButton" }, cancellationToken: TestContext.CancellationToken);
        Assert.IsTrue(refused.IsError);
        Assert.AreEqual(RecordingAccess.Refusal, Text(refused));
    }

    /// <summary>
    /// The in-app assistant reads a library's documentation through the same tools, in the same process: the library's tools
    /// for the one it asks about, then a call of one of them. What it says with them is AssistantTests'.
    /// </summary>
    [TestMethod]
    public async Task TheAssistant_Should_ReadALibrarysDocs()
    {
        await using var platform = new FakeBitPlatform();
        await using var server = await StartServer(platform);
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var functions = scope.ServiceProvider.GetRequiredService<AppChatbot>().GetAIFunctions().ToDictionary(function => function.Name);

        var bmageTools = await Invoke(functions["GetBitLibraryTools"], new() { ["library"] = "bit Bmage" });
        Assert.Contains("SearchBmage", bmageTools);
        Assert.Contains("GetBmageRecipe", bmageTools);
        Assert.DoesNotContain("SearchBitBlazorUI", bmageTools, "One library's tools at a time.");

        Assert.Contains("no bit platform library named Photoshop", await Invoke(functions["GetBitLibraryTools"], new() { ["library"] = "Photoshop" }));

        using var arguments = JsonDocument.Parse("""{ "query": "an image editor" }""");
        var answer = await Invoke(functions["CallBitLibraryTool"], new() { ["toolName"] = "SearchBmage", ["arguments"] = arguments.RootElement });
        Assert.StartsWith(FakeBitPlatform.BmageAnswer, answer);

        var feedback = await Invoke(functions["CallBitLibraryTool"], new() { ["toolName"] = "SendBitPlatformFeedback", ["arguments"] = null });
        Assert.Contains("not a tool GetBitLibraryTools lists", feedback, "Only the libraries' tools: feedback reaches people.");
    }

    /// <summary>The server, with the far side of /public-mcp stood in by <paramref name="platform"/>.</summary>
    private async Task<AppTestServer> StartServer(FakeBitPlatform platform, ISender? sender = null, Action<IServiceCollection>? configureServices = null, Action<Microsoft.Extensions.Configuration.ConfigurationManager>? configure = null, MovableClock? clock = null)
    {
        await platform.Start(TestContext.CancellationToken);

        var server = new AppTestServer();

        await server.Build(configureTestServices: services =>
        {
            // Last in the pipeline but the socket: everything /public-mcp reaches is answered by the fake.
            services.AddHttpClient(DocsMcpHttp.ClientName).AddHttpMessageHandler(() => new FakeBitPlatform.Handler(platform));

            // These tests are about the documentation, not the license: every project gets it, unless a test says otherwise.
            services.Replace(ServiceDescriptor.Scoped<IDocsMcpAccess, OpenAccess>());

            if (sender is not null)
            {
                services.Replace(ServiceDescriptor.Singleton(sender));
            }

            if (clock is not null)
            {
                services.Replace(ServiceDescriptor.Singleton(serviceProvider => ActivatorUtilities.CreateInstance<DocsMcpProxy>(serviceProvider, clock)));
            }

            configureServices?.Invoke(services);
        }, configureTestConfiguration: configuration =>
        {
            configuration["DocsMcp:FeedbackEmailAddress"] = TeamAddress;

            foreach (var (archive, checksum) in FakeBitPlatform.CliChecksums)
            {
                configuration[$"DocsMcp:CodeIndex:CliChecksums:{archive}"] = checksum;
            }

            configure?.Invoke(configuration);
        }).Start(TestContext.CancellationToken);

        return server;
    }

    private async Task<McpClient> Connect(AppTestServer server, string? query = null)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(server.ApiAppAddress, query is null ? "public-mcp" : $"public-mcp?{query}"),
            TransportMode = HttpTransportMode.StreamableHttp
        });

        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.CancellationToken);
    }

    private async Task<string[]> ToolNames(McpClient mcp)
        => [.. (await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken)).Select(tool => tool.Name)];

    private async Task<string> Call(McpClient mcp, string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await mcp.CallToolAsync(tool, arguments ?? [], cancellationToken: TestContext.CancellationToken);

        var text = Text(result);
        Assert.IsFalse(result.IsError ?? false, text);

        return text;
    }

    /// <summary>What a function of the assistant returned, as the model reads it.</summary>
    private async Task<string> Invoke(AIFunction function, AIFunctionArguments arguments)
        => await function.InvokeAsync(arguments, TestContext.CancellationToken) switch
        {
            JsonElement { ValueKind: JsonValueKind.String } text => text.GetString()!,
            var result => result?.ToString() ?? ""
        };

    private static string Text(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    /// <summary>Keeps the emails the app sends rather than handing them to an SMTP server.</summary>
    public sealed class CapturingSender : ISender
    {
        public ConcurrentQueue<IFluentEmail> Sent { get; } = [];

        public SendResponse Send(IFluentEmail email, CancellationToken? token = null)
        {
            Sent.Enqueue(email);
            return new SendResponse();
        }

        public Task<SendResponse> SendAsync(IFluentEmail email, CancellationToken? token = null) => Task.FromResult(Send(email, token));
    }

    /// <summary>Answers every project but one, and remembers which it was asked about.</summary>
    private sealed class OpenAccess : IDocsMcpAccess
    {
        public ValueTask<DocsMcpAccessDecision> Decide(string? projectId, CancellationToken cancellationToken) => ValueTask.FromResult(DocsMcpAccessDecision.Allowed);
    }

    private sealed class RecordingAccess : IDocsMcpAccess
    {
        public const string UnlicensedProject = "unlicensed-project";

        public const string Refusal = "This project's license doesn't cover the bit platform's documentation tools.";

        public ConcurrentQueue<string?> Asked { get; } = [];

        public ValueTask<DocsMcpAccessDecision> Decide(string? projectId, CancellationToken cancellationToken)
        {
            Asked.Enqueue(projectId);
            return ValueTask.FromResult(projectId is UnlicensedProject or null ? new DocsMcpAccessDecision(Refusal) : DocsMcpAccessDecision.Allowed);
        }
    }

    public TestContext TestContext { get; set; } = default!;
}
