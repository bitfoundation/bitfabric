using System.Net;
using Bit.Fabric.LandingPage.Client.Components.Pages;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure.Api;
using Bunit;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// What bitfabric.co's pages do with an api that answers late or not at all (bitfabric-internal/specs/home-page.md, "The
/// release notes"), and the pages a first visit runs on the server, which keep what the visitor already sees.
/// </summary>
[TestClass]
public class SiteReleaseNotesTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ALateAnswer_Should_NotReplaceTheVersionPickedSince()
    {
        var late = new TaskCompletionSource<ReleaseNotesDto?>();
        var api = A.Fake<IReleaseNotesClient>();
        A.CallTo(() => api.GetVersions(A<CancellationToken>._)).Returns(Versions);
        A.CallTo(() => api.GetNotes("11.1.0", A<string?>._, A<CancellationToken>._)).Returns(late.Task);
        A.CallTo(() => api.GetNotes("11.2.0", A<string?>._, A<CancellationToken>._)).Returns(NotesOf("11.2.0"));

        await using var server = new LandingTestServer();
        server.Build(services => services.Replace(ServiceDescriptor.Scoped(_ => api)));
        await using var ctx = server.CreateBunitContext();

        var page = ctx.Render<ReleasesPage>(p => p.Add(x => x.Version, "11.1.0"));
        page.Render(p => p.Add(x => x.Version, "11.2.0"));
        page.WaitForAssertion(() => Assert.Contains("Highlight of 11.2.0", page.Markup));

        await page.InvokeAsync(() => late.SetResult(NotesOf("11.1.0")));

        Assert.Contains("Highlight of 11.2.0", page.Markup);
        Assert.DoesNotContain("Highlight of 11.1.0", page.Markup);
    }

    [TestMethod]
    public async Task AnApiThatFails_Should_BeSaid_WithoutAnotherVersionsNotes_AndBeTriedAgain()
    {
        var api = A.Fake<IReleaseNotesClient>();
        A.CallTo(() => api.GetVersions(A<CancellationToken>._)).Returns(Versions);
        A.CallTo(() => api.GetNotes("11.1.0", A<string?>._, A<CancellationToken>._)).Returns(NotesOf("11.1.0"));
        A.CallTo(() => api.GetNotes("11.2.0", A<string?>._, A<CancellationToken>._)).Throws(new HttpRequestException("The api doesn't answer.")).Once().Then.Returns(NotesOf("11.2.0"));

        await using var server = new LandingTestServer();
        server.Build(services => services.Replace(ServiceDescriptor.Scoped(_ => api)));
        await using var ctx = server.CreateBunitContext();

        var page = ctx.Render<ReleasesPage>(p => p.Add(x => x.Version, "11.1.0"));
        page.WaitForAssertion(() => Assert.Contains("Highlight of 11.1.0", page.Markup));

        page.Render(p => p.Add(x => x.Version, "11.2.0"));
        page.WaitForElement("[role=alert]");
        Assert.DoesNotContain("Highlight of 11.1.0", page.Markup, "Another version's notes stand under this one's address.");

        page.Find("[role=alert] button").Click();
        page.WaitForAssertion(() => Assert.Contains("Highlight of 11.2.0", page.Markup));
        Assert.IsEmpty(page.FindAll("[role=alert]"));
    }

    /// <summary>The server waits for the api while it makes a page, and the page without the stories is better than none.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ASilentApi_Should_BeWaitedForAFewSecondsOnly()
    {
        using var http = new HttpClient(new Api(async cancellationToken => await Task.Delay(Timeout.Infinite, cancellationToken))) { BaseAddress = new("http://localhost/") };
        var client = new ReleaseNotesClient(http);

        foreach (var call in new Func<Task>[] { () => client.GetStories("en-US", TestContext.CancellationToken), () => client.GetNotes("11.2.0", "en-US", TestContext.CancellationToken), () => client.GetVersions(TestContext.CancellationToken) })
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => call().WaitAsync(TimeSpan.FromSeconds(10), TestContext.CancellationToken));
        }
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task TheStories_Should_BeAskedForOncePerLanguage()
    {
        var asked = 0;
        using var http = new HttpClient(new Api(_ => { asked++; return Task.CompletedTask; })) { BaseAddress = new("http://localhost/") };
        var client = new ReleaseNotesClient(http);

        foreach (var language in new[] { "en-US", "en-US", "fa-IR", "fa-IR" })
        {
            Assert.IsNotNull(await client.GetStories(language, TestContext.CancellationToken));
        }

        Assert.AreEqual(2, asked);
    }

    /// <summary>
    /// A page run on the server keeps, from its first render, all that the prerendered one showed: only WebAssembly draws it
    /// in two parts.
    /// </summary>
    [TestMethod]
    public async Task APageRunOnTheServer_Should_KeepWhatTheVisitorSees()
    {
        await using var server = new LandingTestServer();
        server.Build();
        await using var ctx = server.CreateBunitContext();

        var features = ctx.Render<FeaturesPage>();
        var first = features.FindAll(".ah-band").Count;
        await Task.Delay(500, TestContext.CancellationToken);
        Assert.HasCount(first, features.FindAll(".ah-band"), "Some of /features' bands came later than the rest.");

        Assert.IsNotEmpty(ctx.Render<OpenSourceLicensesPage>().FindAll(".acknowledgements"), "The licenses came later than the rest of their page.");
    }

    private static readonly ReleaseVersionDto[] Versions = [new() { Version = "11.2.0", ReleasedOn = new(2026, 12, 18) }, new() { Version = "11.1.0", ReleasedOn = new(2026, 12, 10) }];

    private static ReleaseNotesDto NotesOf(string version) => new()
    {
        Version = version,
        ReleasedOn = new(2026, 12, 18),
        Groups = [new() { Title = "Group", Highlights = [new() { Icon = "Rocket", Title = $"Highlight of {version}", Text = "Text" }] }]
    };

    private sealed class Api(Func<CancellationToken, Task> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await answer(cancellationToken);

            return new(HttpStatusCode.OK) { Content = new StringContent("""{"major":11,"language":"en","title":"T","lead":"L","ctaText":"C","ctaUrl":"/new","stories":[]}""", System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
