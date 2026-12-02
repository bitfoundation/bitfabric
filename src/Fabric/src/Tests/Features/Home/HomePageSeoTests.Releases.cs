using System.Net;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Bit.Fabric.Server.Web.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The release notes as a crawler and an AI agent read them (bitfabric-internal/specs/home-page.md, "The release notes",
/// 2026-12-01): /releases and a page per version, rendered on the server with the version's highlights, in the sitemap, in
/// llms.txt and llms-full.txt, and linked from the stories the home page prerenders; a version without notes answers 404.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>The list of versions, then a page per version, as the sitemap lists them.</summary>
    private static string[] ReleasePages => [PageUrls.Releases, .. ReleaseNotesCatalog.All.Select(notes => PageUrls.Release(notes.Version))];

    [TestMethod]
    public async Task AVersionsPage_Should_BeRenderedOnTheServer_WithItsHighlights_AndListedForCrawlersAndAgents()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        var origin = server.WebAppAddress.ToString().TrimEnd('/');
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };

        foreach (var notes in ReleaseNotesCatalog.All)
        {
            var path = $"/en-US{PageUrls.Release(notes.Version)}";
            var html = await GetPage(server, Googlebot, path);
            var head = Head(html);

            Assert.AreEqual(string.Format(CultureInfo.InvariantCulture, AppStrings.ReleasesVersionTitle, notes.Version), Match(head, "<title>([^<]*)</title>"), $"{path}'s title");
            Assert.AreEqual($"{origin}{path}", Match(head, "<link rel=\"canonical\" href=\"([^\"]*)\""), $"{path}'s canonical");
            AssertOneH1(html, string.Format(CultureInfo.InvariantCulture, AppStrings.ReleasesVersionTitle, notes.Version));

            var text = PlainText(html);
            foreach (var group in notes.Groups)
            {
                Assert.IsTrue(Contains(text, group.Title.En), $"{path} has its group \"{group.Title.En}\".");
            }
            foreach (var highlight in notes.Highlights)
            {
                Assert.IsTrue(Contains(text, highlight.Title.En) && Contains(text, highlight.Text.En), $"{path} has its highlight \"{highlight.Title.En}\" in the prerendered page.");
            }
            AssertNoDotNetAlone(text, path);

            var jsonLd = JsonLdOf(html);
            Assert.Contains($"\"datePublished\":\"{notes.ReleasedOn:yyyy-MM-dd}\"", jsonLd, $"{path} says when its version came out.");
            Assert.Contains("\"BreadcrumbList\"", jsonLd);

            // Its Markdown copy, which llms-full.txt takes
            var markdown = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Release(notes.Version)), TestContext.CancellationToken);
            Assert.Contains($"url: {origin}{path}\n", markdown);
            Assert.Contains(notes.Highlights.First().Text.En, markdown);
        }

        // The Persian page is in Persian
        var latest = ReleaseNotesCatalog.Latest;
        var persian = PlainText(await GetPage(server, Googlebot, $"/fa-IR{PageUrls.Release(latest.Version)}"));
        Assert.IsTrue(Contains(persian, latest.Groups[0].Title.Fa), "The Persian page has its groups in Persian.");
        Assert.IsTrue(Contains(persian, latest.Highlights.First().Title.Fa), "And its highlights.");

        // /releases lists every version, each linked under the page's culture
        var list = await GetPage(server, Googlebot, $"/en-US{PageUrls.Releases}");
        AssertOneH1(list, AppStrings.ReleasesPageTitle);
        foreach (var notes in ReleaseNotesCatalog.All)
        {
            Assert.Contains($"href=\"/en-US{PageUrls.Release(notes.Version)}\"", list, $"/releases links {notes.Version}.");
        }

        // The home page's stories, prerendered, link the newest stable version's page
        Assert.Contains($"href=\"/en-US{PageUrls.Release(latest.Version)}\"", await GetHomePage(server, Googlebot), "The home page leads crawlers to the version's page.");

        // llms.txt names each version's page
        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        Assert.Contains($"]({origin}/en-US{PageUrls.Releases})", llms);
        foreach (var notes in ReleaseNotesCatalog.All)
        {
            Assert.Contains($"[{notes.Version}]({origin}/en-US{PageUrls.Release(notes.Version)})", llms);
        }
    }

    /// <summary>
    /// An address under /releases that names a version without notes ends at the not-found page with a 404, like any unknown
    /// address: the page takes any version from its address, so Server.Web sends it there before it renders.
    /// </summary>
    [TestMethod]
    public async Task AnUnknownVersion_Should_EndAtTheNotFoundPage()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server.WebAppAddress };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Googlebot);

        foreach (var path in new[] { "/en-US/releases/9.9.9", "/fa-IR/releases/11.0.0-pre-99", "/releases/no-such-version", "/en-US/releases/v-11.0.0" })
        {
            using var response = await client.GetAsync(path, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{path} ends at {response.RequestMessage!.RequestUri} with {(int)response.StatusCode}.");
            Assert.Contains(PageUrls.NotFound, response.RequestMessage!.RequestUri!.AbsolutePath, $"{path} ends at the not-found page.");
        }
    }

    /// <summary>
    /// The one-line installers install the newest bit CLI the release notes list, not the newest on nuget.org, which can be
    /// a prerelease left out of the list because it has a problem (bitfabric-internal/specs/home-page.md, "The release
    /// notes", 2026-12-01). They try the newest few, newest first, as nuget.org may not have the newest yet.
    /// </summary>
    [TestMethod]
    public async Task TheInstallers_Should_InstallTheNewestBitCliTheReleaseNotesList()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };
        var listed = string.Join(' ', ReleaseNotesCatalog.All.Take(InstallerEndpoints.MaxVersionsTried).Select(notes => notes.Version));

        var shell = await client.GetStringAsync("/install.sh", TestContext.CancellationToken);
        Assert.Contains($"local bit_cli_versions='{listed}'", shell);

        var powerShell = await client.GetStringAsync("/install.ps1", TestContext.CancellationToken);
        Assert.Contains($"$bitCliVersions = '{listed}'", powerShell);

        foreach (var script in new[] { shell, powerShell })
        {
            Assert.DoesNotContain("--prerelease", script, "No version from nuget.org alone.");
            Assert.DoesNotContain("{{", script);
        }

        Assert.AreSequenceEqual(new[] { "11.0.0" }, InstallerEndpoints.BitCliVersions(new() { BitCliVersion = "11.0.0" }).ToArray(), "A pinned version is the one they install.");
    }

    [TestMethod]
    public async Task TheVersionTheManualLineInstalls_Should_BeServedForThePagesInTheBrowser()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };

        Assert.AreEqual(TestBitCliInstallVersion.Version, await client.GetStringAsync($"/{ClientBitCliInstallVersion.Path}", TestContext.CancellationToken));
    }
}
