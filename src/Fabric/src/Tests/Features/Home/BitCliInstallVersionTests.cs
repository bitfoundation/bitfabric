using System.Net;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Infrastructure.Services;
using Bit.Fabric.LandingPage.Server;
using Bit.Fabric.LandingPage.Server.Features.Install;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The version the line that installs bit CLI from nuget.org names (bitfabric-internal/specs/getting-started.md): the newest
/// the release notes list that nuget.org has, the pinned one when the server pins one, and none when nuget.org doesn't answer.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class BitCliInstallVersionTests
{
    [TestMethod]
    public async Task TheLine_Should_NameTheNewestListedVersionNuGetHas()
    {
        // NuGet doesn't have 11.0.0 yet, whose notes came first, and has 11.0.0-pre-27, which the notes leave out.
        var nuGet = new NuGetIndex("11.0.0-pre-25", "11.0.0-pre-26", "11.0.0-pre-27");
        var installVersion = Server(nuGet, listed: ["11.0.0", "11.0.0-pre-26", "11.0.0-pre-25"]);

        Assert.AreEqual("11.0.0-pre-26", await installVersion.Get(CancellationToken.None));
        Assert.AreEqual(ServerBitCliInstallVersion.IndexUrl, nuGet.Asked.Single());

        nuGet.Versions = ["11.0.0-pre-26", "11.0.0"];

        Assert.AreEqual("11.0.0-pre-26", await installVersion.Get(CancellationToken.None), "nuget.org is asked again only after a while.");
        Assert.HasCount(1, nuGet.Asked);

        installVersion.Clock.Now += ServerBitCliInstallVersion.Fresh;

        Assert.AreEqual("11.0.0", await installVersion.Get(CancellationToken.None), "Once nuget.org has the release, the line names it.");
    }

    [TestMethod]
    public async Task ANuGetThatDoesntAnswer_Should_LeaveTheLineWithoutAVersion()
    {
        var nuGet = new NuGetIndex("11.0.0-pre-26") { Answers = false };
        var installVersion = Server(nuGet, listed: ["11.0.0-pre-26"]);

        Assert.IsNull(await installVersion.Get(CancellationToken.None));
        Assert.AreEqual("dotnet tool install --global Bit.Cli --prerelease", NewProjectAnswers.ManualInstallLine(null));

        nuGet.Answers = true;
        installVersion.Clock.Now += ServerBitCliInstallVersion.Retry;

        Assert.AreEqual("11.0.0-pre-26", await installVersion.Get(CancellationToken.None), "It asks again a minute later.");
    }

    [TestMethod]
    public async Task APinnedVersion_Should_BeTheLinesWithoutAskingNuGet()
    {
        var nuGet = new NuGetIndex("11.0.0-pre-26");
        var installVersion = Server(nuGet, listed: ["11.0.0-pre-26"], pinned: "11.0.0-pre-24");

        Assert.AreEqual("11.0.0-pre-24", await installVersion.Get(CancellationToken.None));
        Assert.IsEmpty(nuGet.Asked);
    }

    [TestMethod]
    public void TheLines_Should_InstallTheVersionTheyAreGiven()
    {
        Assert.AreEqual("dotnet tool install --global Bit.Cli --version 11.0.0-pre-26", NewProjectAnswers.ManualInstallLine("11.0.0-pre-26"));
        Assert.AreEqual($"dotnet tool install --global Bit.Cli --version 11.0.0-pre-26{Environment.NewLine}bit new Bluebird --yes", NewProjectAnswers.ManualLinesFor("new Bluebird --yes", "11.0.0-pre-26"));
        Assert.AreEqual("dotnet tool install --global Bit.Cli --prerelease", NewProjectAnswers.ManualInstallLine("11.0.0; rm -rf ~"), "Only a version's characters go into the line.");
        Assert.IsFalse(ClientBitCliInstallVersion.IsVersion("<html>"));

        var localizer = new NullStringLocalizer();
        Assert.AreEqual("dotnet tool install --global Bit.Cli --version 11.0.0-pre-26", AppCliGuide.Installs(localizer, "11.0.0-pre-26")[^1].Line);
    }

    private static TestServerBitCliInstallVersion Server(NuGetIndex nuGet, string[] listed, string? pinned = null)
    {
        var clock = new SettableClock();
        var settings = new LandingServerSettings { Install = new() { BitCliVersion = pinned } };

        return new TestServerBitCliInstallVersion(new NuGetClients(nuGet), settings, clock) { Listed = listed };
    }

    private sealed class TestServerBitCliInstallVersion(IHttpClientFactory httpClientFactory, LandingServerSettings settings, SettableClock clock)
        : ServerBitCliInstallVersion(httpClientFactory, Microsoft.Extensions.Options.Options.Create(settings), clock, NullLogger<ServerBitCliInstallVersion>.Instance)
    {
        public SettableClock Clock { get; } = clock;
    }

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>nuget.org's index of bit.cli, as its package content API answers.</summary>
    private sealed class NuGetIndex(params string[] versions) : HttpMessageHandler
    {
        public string[] Versions { get; set; } = versions;

        public bool Answers { get; set; } = true;

        public List<Uri> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);

            if (Answers is false)
                throw new HttpRequestException("nuget.org can't be reached.");

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { versions = Versions }))
            });
        }
    }

    private sealed class NuGetClients(NuGetIndex index) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(index, disposeHandler: false);
    }

    private sealed class NullStringLocalizer : IStringLocalizer<LandingStrings>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] => new(name, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
