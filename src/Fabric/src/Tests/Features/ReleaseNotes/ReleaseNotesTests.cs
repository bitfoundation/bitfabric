using System.Reflection;
using Bit.BlazorUI;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes;

namespace Bit.Fabric.Tests.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes api, as anyone reads it without signing in (bitfabric-internal/specs/home-page.md, "The release
/// notes"): the versions newest first, a version's highlights in English or Persian, as Markdown and by group, and the site's
/// stories, which have a list of their own. Their sources, release-notes.json and release-stories.json, are checked too,
/// since they are edited by hand.
/// </summary>
[TestClass]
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
        Assert.AreSequenceEqual(new[] { "11.1.0", "11.1.0-pre-02", "11.1.0-pre-01" }, order.Where(version => version.StartsWith("11.1.0")).ToArray());
        Assert.AreSequenceEqual(new[] { "11.2.0", "11.2.0-pre-02", "11.2.0-pre-01" }, order.Where(version => version.StartsWith("11.2.0")).ToArray());
        Assert.AreSequenceEqual(new[] { "11.3.0-pre-01" }, order.Where(version => version.StartsWith("11.3.0")).ToArray());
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

        var persian = await releaseNotes.GetNotes("11.0.0-pre-26", "fa-IR", TestContext.CancellationToken);
        Assert.AreEqual("fa", persian.Language);
        Assert.IsTrue(persian.IsPrerelease);
        Assert.AreEqual("شروع و ساختن", persian.Groups[0].Title);
        Assert.Contains("### شروع و ساختن", persian.Highlights);
        Assert.Contains("Claude Code", persian.Highlights, "Persian keeps the names in English.");

        Assert.AreEqual("en", (await releaseNotes.GetNotes("11.0.0", "de-DE", TestContext.CancellationToken)).Language, "A language without notes of its own gets English.");

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => releaseNotes.GetNotes("9.9.9", "en", TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => releaseNotes.GetNotes("v-11.0.0", "en", TestContext.CancellationToken), "A version by bit.json's spelling alone: each has one address.");
    }

    /// <summary>
    /// The site's stories (2026-12-17, bitfoundation/bitfabric#815): the founder's picks of bit Fabric 11's highlights, from
    /// several versions, in order of importance, opened by a new one on speed, in English or Persian, with their frame.
    /// </summary>
    [TestMethod]
    public async Task TheApi_Should_GiveTheStoriesInTheirOwnOrder_InEnglishOrPersian()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var anonymous = server.CreateAppClient();
        var releaseNotes = anonymous.GetController<IReleaseNotesController>();

        var english = await releaseNotes.GetStories("en-US", TestContext.CancellationToken);
        Assert.AreEqual(11, english.Major);
        Assert.AreEqual("en", english.Language);
        Assert.AreEqual("bit Fabric 11.2 has been released", english.Title);
        Assert.AreEqual("Start my project", english.CtaText);
        Assert.AreEqual(PageUrls.NewProject, english.CtaUrl);
        Assert.AreSequenceEqual(new[]
        {
            "Your apps open instantly, on every platform",
            "See every page before it's built",
            "Your AI builds on what your app already has",
            "Your app looks at home on every device",
            "Your app, your server",
            "Go live at low cost",
            "Always up, and you hear it first",
            "Find out what your app is missing, free",
            "Sign in with one tap",
            "Bring what you already have",
            "Change your app without a release"
        }, english.Stories.Select(story => story.Title).ToArray(), "The founder's order, not the versions'.");
        Assert.AreEqual("In your app", english.Stories[0].Group);
        Assert.AreEqual("SpeedHigh", english.Stories[0].Icon);

        var persian = await releaseNotes.GetStories("fa-IR", TestContext.CancellationToken);
        Assert.AreEqual("fa", persian.Language);
        Assert.AreEqual("bit Fabric 11.2 منتشر شد", persian.Title);
        Assert.AreEqual("پروژه‌ام را شروع کنم", persian.CtaText);
        Assert.HasCount(english.Stories.Count, persian.Stories);
        Assert.AreEqual("در اپ شما", persian.Stories[0].Group);

        Assert.AreEqual("en", (await releaseNotes.GetStories("de-DE", TestContext.CancellationToken)).Language, "A language without stories of its own gets English.");
    }

    /// <summary>
    /// release-notes.json, which the release-notes skill writes each release's highlights into by hand: every highlight in
    /// English and Persian with an icon the app has.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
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
            }

            foreach (var highlight in notes.Highlights)
            {
                Assert.Contains(highlight.Icon, icons, $"{notes.Version}'s \"{highlight.Title.En}\" has an icon the app has.");
            }
        }

        Assert.IsFalse(ReleaseNotesCatalog.Latest.IsPrerelease);
        Assert.AreEqual(ReleaseNotesCatalog.All[0], ReleaseNotesCatalog.Newest);
    }

    /// <summary>
    /// release-stories.json, edited by hand when the founder picks the stories again: every text in English and Persian,
    /// an icon the app has, a call to action to a page of the site, and the major version bit Fabric's newest release is on,
    /// so a new major version's first notes ask for its own stories.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheStoriesFile_Should_GiveEveryStoryInEnglishAndPersian_ForTheNewestMajorVersion()
    {
        var icons = typeof(BitIconName).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        var stories = ReleaseStoriesCatalog.Stories;

        Assert.AreEqual(ReleaseNotesCatalog.Newest.Version.Split('.')[0], stories.Major.ToString(CultureInfo.InvariantCulture), "The stories are about the major version of the newest release.");
        Assert.IsNotEmpty(stories.Stories);
        Assert.StartsWith("/", stories.Cta.Url, "The call to action leads to a page of the site.");

        foreach (var text in new[] { stories.Title, stories.Lead, stories.Cta.Text }.Concat(stories.Stories.SelectMany(story => new[] { story.Group, story.Title, story.Text })))
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text.En), "A story's text without its English.");
            Assert.MatchesRegex(@"\p{IsArabic}", text.Fa, $"\"{text.En}\" is in Persian.");
        }

        foreach (var story in stories.Stories)
        {
            Assert.Contains(story.Icon, icons, $"\"{story.Title.En}\" has an icon the app has.");
        }

        Assert.HasCount(stories.Stories.Length, stories.Stories.Select(story => story.Title.En).Distinct(), "A story once.");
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
                Assert.IsTrue(packages.TryGetValue("Bit.BlazorUI", out var blazorUI), $"{version} on {framework} brings bit BlazorUI.");
                Assert.AreEqual(version.Split('.')[0], blazorUI.Split('.')[0], $"{version} on {framework} brings a bit BlazorUI of its own major version.");
                Assert.IsLessThanOrEqualTo(0, ReleaseNotesCatalog.VersionComparer.Instance.Compare(blazorUI, version), $"{version} on {framework} brings a bit BlazorUI no newer than itself, as 11.2.0 ships on 11.2.0-pre-03 and 11.3.0-pre-01 on 11.2.0.");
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
