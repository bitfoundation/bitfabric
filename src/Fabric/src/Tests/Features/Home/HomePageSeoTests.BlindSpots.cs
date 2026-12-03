using System.Net;
using System.Text.Json;
using Bit.Fabric.Client.Core.Components.Pages.Home;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /blind-spots as a crawler reads it, and the skill it introduces, read from skills/blind-spots in this repository: the page
/// introduces the skill rather than bit Fabric, installs exactly the files the skill has, from where they are, names the
/// groups its checklist has, and shows the QR code it carries for an event.
/// </summary>
public partial class HomePageSeoTests
{
    [TestMethod]
    public async Task TheBlindSpotsPage_Should_IntroduceTheSkill_AndInstallTheFilesItHas()
    {
        await using var server = await StartPrerenderingServer();
        var origin = server.WebAppAddress.ToString().TrimEnd('/');

        var html = await GetPage(server, Googlebot, $"/en-US{PageUrls.BlindSpots}");
        Assert.AreEqual("Blind Spots: find what your app is missing, with your own AI", Match(Head(html), "<title>([^<]*)</title>"));
        AssertOneH1(html, "Find your app's blind spots.");
        AssertBandsInOrder(html, "why", "checks", "how", "private", "install", "questions");

        // It installs exactly the skill's files, from where they are, into the folders the agents read, and says how to run it
        var skill = BlindSpotsSkill();
        var files = Directory.GetFiles(skill).Select(Path.GetFileName).Where(file => file is not "README.md").Order().ToArray();
        Assert.AreSequenceEqual(AppBlindSpotsGuide.Files.Order().ToArray(), files, "The page installs every file the skill has, and only those.");
        var text = PlainText(html);
        // The open tab's, Claude Code's; the other agents' tab renders its own once it's opened, and the page names both folders
        Assert.Contains(AppBlindSpotsGuide.ShellLine(AppBlindSpotsGuide.ClaudeCodeFolder), text, "The page gives the line that installs it on macOS and Linux.");
        Assert.Contains(AppBlindSpotsGuide.PowerShellLine(AppBlindSpotsGuide.ClaudeCodeFolder), text, "The page gives the line that installs it in Windows.");
        foreach (var folder in new[] { AppBlindSpotsGuide.ClaudeCodeFolder, AppBlindSpotsGuide.AgentsFolder })
        {
            Assert.Contains(folder[..folder.LastIndexOf('/')], text, $"The page names {folder}'s folder.");
        }
        Assert.Contains(AppBlindSpotsGuide.RunLine, text);
        Assert.Contains($"href=\"{AppBlindSpotsGuide.RepositoryUrl}\"", html, "The page leads to the skill on GitHub.");
        Assert.AreEqual("blind-spots", Match(File.ReadAllText(Path.Combine(skill, "SKILL.md")), "(?m)^name: ([a-z-]+)$"), $"\"{AppBlindSpotsGuide.RunLine}\" runs the skill by its name.");

        // Every group of its checklist, and as many features as the page says
        var features = File.ReadAllText(Path.Combine(skill, "FEATURES.md"));
        var groups = Regex.Matches(features, @"(?m)^## (?<name>.+?) \(`[a-z-]+`\)$").Select(group => group.Groups["name"].Value).ToArray();
        Assert.Contains($"Nearly 500 features, in {groups.Length} groups", text);
        foreach (var group in groups)
        {
            Assert.Contains(WebUtility.HtmlEncode(group), html, $"The page names the checklist's group \"{group}\".");
        }
        Assert.IsInRange(450, 500, Regex.Matches(features, @"(?m)^\| [a-z0-9-]+ \| [^|]+ \| [1-5] \|").Count, "The checklist has nearly 500 features.");

        // The QR code is served, for any phone that scans it
        using var client = NoRedirectClient(server);
        using var qr = await client.GetAsync($"/{AppBlindSpotsGuide.QrImage}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, qr.StatusCode);
        Assert.Contains(AppBlindSpotsGuide.QrImage, html);

        // It introduces the skill, not bit Fabric: no way into making a project
        var page = html[html.IndexOf("class=\"ah-page bs\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain($"href=\"/en-US{PageUrls.NewProject}\"", page, "The page doesn't lead to making a bit Fabric project.");

        using var document = JsonDocument.Parse(JsonLdOf(html));
        var graph = AssertJsonLdOfAPage(document, origin, PageUrls.BlindSpots, "WebPage", "SoftwareSourceCode", "BreadcrumbList");
        Assert.AreEqual(AppBlindSpotsGuide.RepositoryUrl, graph[1].GetProperty("codeRepository").GetString());
    }

    /// <summary>The report's template keeps the contract SKILL.md gives the agent: the blocks it fills in and the one it never loads anything outside.</summary>
    [TestMethod]
    public void TheBlindSpotsReportTemplate_Should_KeepTheBlocksTheSkillFillsIn_AndLoadNothing()
    {
        var skill = BlindSpotsSkill();
        var instructions = File.ReadAllText(Path.Combine(skill, "SKILL.md"));
        var template = File.ReadAllText(Path.Combine(skill, "REPORT-TEMPLATE.html"));

        foreach (var file in AppBlindSpotsGuide.Files.Where(file => file is not "SKILL.md"))
        {
            Assert.Contains($"]({file})", instructions, $"SKILL.md links {file}.");
        }
        foreach (var marker in new[] { "/* REPORT: the AI that ran the Blind Spots skill fills this object in. */", "/* END REPORT */", "/* CATALOG: generated from FEATURES.md. */", "/* END CATALOG */" })
        {
            Assert.Contains(marker, template);
        }
        Assert.Contains("content=\"default-src 'none';", template, "Its security policy forbids loading anything.");
        Assert.DoesNotMatchRegex(new Regex("(src|href)=\"https?://(?!bitfabric\\.co)"), template, "It loads nothing from the internet.");
    }

    /// <summary>The skill's folder, found from the tests' own folder up to the repository's root.</summary>
    private static string BlindSpotsSkill()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var skill = Path.Combine(folder.FullName, "skills", "blind-spots");
            if (File.Exists(Path.Combine(skill, "SKILL.md")))
                return skill;
        }

        throw new DirectoryNotFoundException("The Blind Spots skill (skills/blind-spots) isn't in a folder above the tests.");
    }
}
