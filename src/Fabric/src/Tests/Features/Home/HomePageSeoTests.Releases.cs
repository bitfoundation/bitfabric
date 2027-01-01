using System.Net;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.LandingPage.Client.Infrastructure.Services;
using Bit.Fabric.LandingPage.Server.Features.Install;
using Bit.Fabric.LandingPage.Server.Features.Seo;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Microsoft.AspNetCore.Builder;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The release notes as a crawler and the installers read them (bitfabric-internal/specs/home-page.md, "The release notes",
/// 2026-12-01): a page per version, rendered on the server with the version's highlights, and the versions the installers and
/// the pages' manual line install.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>The list of versions, then a page per version, as the sitemap lists them.</summary>
    private static string[] ReleasePages => [LandingRoutes.Releases, .. ReleaseNotesCatalog.All.Select(notes => LandingRoutes.Release(notes.Version))];

    /// <summary>A version's page carries its highlights and the day the version came out, for a crawler that runs no script.</summary>
    [TestMethod]
    public async Task AVersionsPage_Should_BeRenderedOnTheServer_WithItsHighlights()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");

        foreach (var notes in ReleaseNotesCatalog.All)
        {
            var path = $"/en-US{LandingRoutes.Release(notes.Version)}";
            var html = await GetPage(server, Googlebot, path);

            var text = PlainText(html);
            foreach (var highlight in notes.Highlights)
            {
                Assert.IsTrue(Contains(text, highlight.Title.En) && Contains(text, highlight.Text.En), $"{path} has its highlight \"{highlight.Title.En}\" in the prerendered page.");
            }
            Assert.Contains($"\"datePublished\":\"{notes.ReleasedOn:yyyy-MM-dd}\"", JsonLdOf(html), $"{path} says when its version came out.");
        }
    }

    /// <summary>The notes exist in English and Persian only, so the part that shows them names its own language and direction.</summary>
    [TestMethod]
    [DataRow("de-DE", "en", "ltr")]
    [DataRow("ar-SA", "en", "ltr")]
    [DataRow("fa-IR", "fa", "rtl")]
    public async Task AVersionsNotes_Should_CarryTheLanguageTheyAreWrittenIn(string culture, string language, string direction)
    {
        await using var server = await StartPrerenderingServer();

        var html = await GetPage(server, Googlebot, $"/{culture}{LandingRoutes.Release(ReleaseNotesCatalog.All[0].Version)}");

        var notes = Regex.Matches(html, "<section[^>]* id=\"ah-highlights-\\d+\"[^>]*>");
        Assert.IsNotEmpty(notes);
        foreach (Match section in notes)
        {
            Assert.Contains($"lang=\"{language}\" dir=\"{direction}\"", section.Value);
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
        using var client = new HttpClient { BaseAddress = server.Address };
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
        using var client = new HttpClient { BaseAddress = server.Address };

        Assert.AreEqual(TestBitCliInstallVersion.Version, await client.GetStringAsync($"/{ClientBitCliInstallVersion.Path}", TestContext.CancellationToken));
    }
}
