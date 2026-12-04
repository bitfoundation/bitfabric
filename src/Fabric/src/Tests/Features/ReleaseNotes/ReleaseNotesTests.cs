using System.Reflection;
using Bit.BlazorUI;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes;

namespace Bit.Fabric.Tests.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes api, as anyone reads it without signing in (bitfabric-internal/specs/home-page.md, "The release
/// notes"): the versions newest first, a version's highlights in English or Persian, as Markdown and by group, and the newest
/// stable version's for the site's stories. Its source, release-notes.json, is checked too, since the release-notes skill
/// edits it by hand for every release.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class ReleaseNotesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheApi_Should_ListTheVersionsNewestFirst_AndGiveAVersionsHighlightsInEnglishOrPersian()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var anonymous = server.CreateAppClient();
        var releaseNotes = anonymous.GetController<IReleaseNotesController>();

        var versions = await releaseNotes.GetVersions(TestContext.CancellationToken);
        Assert.AreSequenceEqual(ReleaseNotesCatalog.All.Select(notes => notes.Version).ToArray(), versions.Select(version => version.Version).ToArray());
        var order = versions.Select(version => version.Version).ToList();
        Assert.IsLessThan(order.IndexOf("11.0.0-pre-26"), order.IndexOf("11.0.0"), "A stable version comes after every prerelease of it.");
        Assert.IsLessThan(order.IndexOf("11.0.0"), order.IndexOf("11.1.0-pre-01"), "A prerelease of the next version comes after the last stable one.");
        var stable = versions.Single(version => version.Version is "11.0.0");
        Assert.IsFalse(stable.IsPrerelease);
        Assert.AreEqual(new DateOnly(2026, 12, 2), stable.ReleasedOn);
        var prerelease = versions.Single(version => version.Version is "11.0.0-pre-26");
        Assert.IsTrue(prerelease.IsPrerelease);
        Assert.AreEqual(new DateOnly(2026, 11, 30), prerelease.ReleasedOn);

        var english = await releaseNotes.GetNotes("11.0.0", "en-US", TestContext.CancellationToken);
        Assert.AreEqual("en", english.Language);
        Assert.AreEqual("Starting and building", english.Groups[0].Title);
        Assert.AreEqual("See every page before it's built", english.Groups[0].Highlights[0].Title);
        Assert.AreEqual("Devices3", english.Groups[0].Highlights[0].Icon);
        Assert.StartsWith("### Starting and building\n\n- **See every page before it's built**: Your project's Workbench shows every page", english.Highlights, "The highlights as Markdown, the way a GitHub release's Key Highlights read.");
        Assert.HasCount(english.Groups.Sum(group => group.Highlights.Count), Regex.Matches(english.Highlights, @"(?m)^- \*\*"), "A line per highlight.");
        Assert.IsNotNull(english.Stories, "A stable version has the stories' frame.");
        Assert.AreEqual("bit Fabric 11 has been released", english.Stories.Title);
        Assert.AreEqual("Start my project", english.Stories.CtaText);
        Assert.AreEqual(PageUrls.NewProject, english.Stories.CtaUrl);

        var persian = await releaseNotes.GetNotes("11.0.0-pre-26", "fa-IR", TestContext.CancellationToken);
        Assert.AreEqual("fa", persian.Language);
        Assert.IsTrue(persian.IsPrerelease);
        Assert.AreEqual("شروع و ساختن", persian.Groups[0].Title);
        Assert.Contains("### شروع و ساختن", persian.Highlights);
        Assert.Contains("Claude Code", persian.Highlights, "Persian keeps the names in English.");
        Assert.IsNull(persian.Stories, "The stories show a stable version only.");
        Assert.AreEqual("پروژه‌ام را شروع کنم", (await releaseNotes.GetNotes("11.0.0", "fa-IR", TestContext.CancellationToken)).Stories!.CtaText);

        Assert.AreEqual("en", (await releaseNotes.GetNotes("11.0.0", "de-DE", TestContext.CancellationToken)).Language, "A language without notes of its own gets English.");

        var latest = await releaseNotes.GetLatest("en-US", TestContext.CancellationToken);
        Assert.AreEqual("11.0.0", latest.Version, "The newest stable version, as GitHub's Latest is.");
        Assert.AreEqual(english.Highlights, latest.Highlights);

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => releaseNotes.GetNotes("9.9.9", "en", TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => releaseNotes.GetNotes("v-11.0.0", "en", TestContext.CancellationToken), "A version by bit.json's spelling alone: each has one address.");
    }

    /// <summary>
    /// release-notes.json, which the release-notes skill writes each release's highlights into by hand: every highlight in
    /// English and Persian with an icon the app has, and none that breaks the site's copy rules, as its pages show them.
    /// </summary>
    [TestMethod, TestCategory("UnitTest")]
    public void TheReleaseNotesFile_Should_GiveEveryHighlightInEnglishAndPersian_WithAnIconTheAppHas()
    {
        var icons = typeof(BitIconName).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.Name).ToHashSet(StringComparer.Ordinal);

        Assert.IsNotEmpty(ReleaseNotesCatalog.All);
        Assert.HasCount(ReleaseNotesCatalog.All.Length, ReleaseNotesCatalog.All.Select(notes => notes.Version).Distinct(), "A version once.");

        foreach (var notes in ReleaseNotesCatalog.All)
        {
            Assert.AreEqual(notes.Version, ReleaseNotesCatalog.VersionComparer.Normalize(notes.Version), $"{notes.Version} is written as bit.json records it.");
            Assert.IsNotEmpty(notes.Groups, $"{notes.Version} has highlights.");

            foreach (var text in notes.Groups.Select(group => group.Title).Concat(notes.Highlights.SelectMany(highlight => new[] { highlight.Title, highlight.Text })))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(text.En), $"{notes.Version} has a text without its English.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(text.Fa), $"{notes.Version}'s \"{text.En}\" has its Persian.");
                Assert.MatchesRegex(@"\p{IsArabic}", text.Fa, $"{notes.Version}'s \"{text.En}\" is in Persian.");

                foreach (var said in new[] { text.En, text.Fa })
                {
                    Assert.DoesNotMatchRegex(@"(?<!C# )\.NET\b", said, $"{notes.Version} names .NET only as C# .NET, as the site does.");
                    Assert.DoesNotContain("license", said, StringComparison.OrdinalIgnoreCase, $"{notes.Version} leaves the license to /pricing.");
                }
            }

            foreach (var highlight in notes.Highlights)
            {
                Assert.Contains(highlight.Icon, icons, $"{notes.Version}'s \"{highlight.Title.En}\" has an icon the app has.");
            }
        }

        foreach (var stable in ReleaseNotesCatalog.All.Where(notes => notes.IsPrerelease is false))
        {
            Assert.IsNotNull(stable.Stories, $"{stable.Version}, a stable version, has the stories' title, line and call to action.");
            foreach (var text in new[] { stable.Stories.Title, stable.Stories.Lead, stable.Stories.Cta.Text })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(text.En) || string.IsNullOrWhiteSpace(text.Fa), $"{stable.Version}'s stories say \"{text.En}\" in English and Persian.");
            }
            Assert.StartsWith("/", stable.Stories.Cta.Url, $"{stable.Version}'s call to action leads to a page of the site.");
        }

        Assert.IsFalse(ReleaseNotesCatalog.Latest.IsPrerelease);
        Assert.AreEqual(ReleaseNotesCatalog.All[0], ReleaseNotesCatalog.Newest);
    }

    /// <summary>
    /// The package caps bit outdated moves a project's packages from bit Boilerplate no higher than: one file per version, which
    /// package-caps.yml writes when the version is published, joins its release notes' entry, and the api gives it to anyone.
    /// </summary>
    [TestMethod]
    public async Task TheApi_Should_GiveAVersionsPackageCapsPerDotNetVersion()
    {
        Assert.IsNotEmpty(PackageCapsCatalog.All, "At least one version has its package caps.");

        foreach (var (version, caps) in PackageCapsCatalog.All)
        {
            Assert.IsNotNull(ReleaseNotesCatalog.Find(version), $"{version}'s package caps go with its release notes.");
            Assert.AreSequenceEqual(new[] { "net10.0", "net11.0" }, caps.Frameworks.Keys.Order(StringComparer.Ordinal).ToArray(), $"{version} has the caps of both .NET versions a project can be made for.");

            foreach (var (framework, packages) in caps.Frameworks)
            {
                Assert.AreEqual(version, packages.GetValueOrDefault("Bit.BlazorUI"), $"{version} on {framework} brings its own bit BlazorUI.");
                foreach (var database in new[] { "Microsoft.EntityFrameworkCore.SqlServer", "Npgsql.EntityFrameworkCore.PostgreSQL", "Microsoft.EntityFrameworkCore.Sqlite", "MySql.EntityFrameworkCore" })
                {
                    Assert.IsTrue(packages.ContainsKey(database), $"{version} on {framework} has {database}, as its caps take every database option.");
                }
            }
        }

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var anonymous = server.CreateAppClient();
        var releaseNotes = anonymous.GetController<IReleaseNotesController>();
        var (newest, expected) = PackageCapsCatalog.All.MaxBy(caps => caps.Key, ReleaseNotesCatalog.VersionComparer.Instance);

        var given = await releaseNotes.GetPackageCaps(newest, TestContext.CancellationToken);
        Assert.AreEqual(newest, given.Version);
        Assert.AreSequenceEqual(expected.Frameworks["net10.0"].OrderBy(p => p.Key, StringComparer.Ordinal).ToArray(), given.Frameworks["net10.0"].OrderBy(p => p.Key, StringComparer.Ordinal).ToArray());

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => releaseNotes.GetPackageCaps("10.7.0", TestContext.CancellationToken), "A version without package caps answers 404.");
    }
}
