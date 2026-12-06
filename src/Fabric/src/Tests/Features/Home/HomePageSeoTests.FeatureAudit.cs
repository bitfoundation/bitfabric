using System.Net;
using System.Text.Json;
using Bit.Fabric.Client.Core.Components.Pages.Home;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /feature-audit as a crawler reads it, and the skill it introduces, read from skills/feature-audit in this repository: the page
/// introduces the skill rather than bit Fabric, installs exactly the files the skill has, from where they are, names the
/// groups its checklist has, and serves the QR code of its own address; the skill's fit check asks bit Fabric's public MCP server.
/// </summary>
public partial class HomePageSeoTests
{
    [TestMethod]
    public async Task TheFeatureAuditPage_Should_IntroduceTheSkill_AndInstallTheFilesItHas()
    {
        await using var server = await StartPrerenderingServer();
        var origin = server.WebAppAddress.ToString().TrimEnd('/');

        var html = await GetPage(server, Googlebot, $"/en-US{PageUrls.FeatureAudit}");
        Assert.AreEqual("Feature Audit: check your app against the new standard, with your own AI", Match(Head(html), "<title>([^<]*)</title>"));
        AssertOneH1(html, "Apps have a new standard.");
        AssertBandsInOrder(html, "why", "checks", "how", "private", "install", "questions");

        // It installs exactly the skill's files, from where they are, into the folders the agents read, and says how to run it
        var skill = FeatureAuditSkill();
        var files = Directory.GetFiles(skill).Select(Path.GetFileName).Where(file => file is not "README.md").Order().ToArray();
        Assert.AreSequenceEqual(AppFeatureAuditGuide.Files.Order().ToArray(), files, "The page installs every file the skill has, and only those.");
        var text = PlainText(html);
        // The open tab's, Claude Code's; the other agents' tab renders its own once it's opened, and the page names both folders
        Assert.Contains(AppFeatureAuditGuide.ShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), text, "The page gives the line that installs it on macOS and Linux.");
        Assert.Contains(AppFeatureAuditGuide.PowerShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), text, "The page gives the line that installs it in Windows.");
        foreach (var folder in new[] { AppFeatureAuditGuide.ClaudeCodeFolder, AppFeatureAuditGuide.AgentsFolder })
        {
            Assert.Contains(folder[..folder.LastIndexOf('/')], text, $"The page names {folder}'s folder.");
        }
        Assert.Contains(AppFeatureAuditGuide.RunLine, text);
        Assert.Contains($"href=\"{AppFeatureAuditGuide.RepositoryUrl}\"", html, "The page leads to the skill on GitHub.");
        Assert.AreEqual("feature-audit", Match(File.ReadAllText(Path.Combine(skill, "SKILL.md")), @"(?m)^name: ([a-z-]+)\r?$"), $"\"{AppFeatureAuditGuide.RunLine}\" runs the skill by its name.");

        // Every group of its checklist, and as many features as the page says
        var features = File.ReadAllText(Path.Combine(skill, "FEATURES.md"));
        var groups = Regex.Matches(features, @"(?m)^## (?<name>.+?) \(`[a-z-]+`\)\r?$").Select(group => group.Groups["name"].Value).ToArray();
        Assert.Contains($"Nearly 500 features, in {groups.Length} groups", text);
        foreach (var group in groups)
        {
            Assert.Contains(WebUtility.HtmlEncode(group), html, $"The page names the checklist's group \"{group}\".");
        }
        Assert.IsInRange(450, 500, Regex.Matches(features, @"(?m)^\| [a-z0-9-]+ \| [^|]+ \| [1-5] \|").Count, "The checklist has nearly 500 features.");

        // The QR code is served, for any phone that scans it
        using var client = NoRedirectClient(server);
        using var qr = await client.GetAsync($"/{AppFeatureAuditGuide.QrImage}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, qr.StatusCode);

        // A link to it shows its own card where it is shared, not bit Fabric's
        var shared = await GetPage(server, TelegramBot, $"/en-US{PageUrls.FeatureAudit}");
        var card = Meta(Head(shared), "property", "og:image");
        Assert.IsNotNull(card, "The page names the picture its link shows.");
        Assert.EndsWith($"/{AppFeatureAuditGuide.ShareCard}", card, "The page shares its own card, not bit Fabric's.");
        Assert.AreEqual(card, Meta(Head(shared), "name", "twitter:image"));
        using var picture = await client.GetAsync(card, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode);
        Assert.IsNotNull(picture.Content.Headers.ContentType, "The card has a type.");
        Assert.AreEqual("image/png", picture.Content.Headers.ContentType.MediaType);

        // It introduces the skill, not bit Fabric: no way into making a project
        var page = html[html.IndexOf("class=\"ah-page fa\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain($"href=\"/en-US{PageUrls.NewProject}\"", page, "The page doesn't lead to making a bit Fabric project.");

        using var document = JsonDocument.Parse(JsonLdOf(html));
        var graph = AssertJsonLdOfAPage(document, origin, PageUrls.FeatureAudit, "WebPage", "SoftwareSourceCode", "BreadcrumbList");
        Assert.AreEqual(AppFeatureAuditGuide.RepositoryUrl, graph[1].GetProperty("codeRepository").GetString());

        // The Persian page is a page of its own, in Persian, with the lines an agent or a terminal is given as they are typed
        var persianHtml = await GetPage(server, Googlebot, $"/fa-IR{PageUrls.FeatureAudit}");
        Assert.Contains("<html lang=\"fa-IR\"", persianHtml);
        var persian = PlainText(persianHtml);
        Assert.Contains(AppStrings.ResourceManager.GetString(nameof(AppStrings.FeatureAuditLead), new CultureInfo("fa-IR"))!, persian, "The Persian page has its Persian lead.");
        foreach (var line in new[] { AppFeatureAuditGuide.AskLine, AppFeatureAuditGuide.ShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), AppFeatureAuditGuide.PowerShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), AppFeatureAuditGuide.RunLine })
        {
            Assert.Contains(line, persian, $"The Persian page gives \"{line}\" as it is typed.");
        }
    }

    /// <summary>The report's template keeps the contract SKILL.md gives the agent: the blocks it fills in and the one it never loads anything outside.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheFeatureAuditReportTemplate_Should_KeepTheBlocksTheSkillFillsIn_AndLoadNothing()
    {
        var skill = FeatureAuditSkill();
        var instructions = File.ReadAllText(Path.Combine(skill, "SKILL.md"));
        var template = File.ReadAllText(Path.Combine(skill, "REPORT-TEMPLATE.html"));

        foreach (var file in AppFeatureAuditGuide.Files.Where(file => file is not "SKILL.md"))
        {
            Assert.Contains($"]({file})", instructions, $"SKILL.md links {file}.");
        }
        foreach (var marker in new[] { "/* REPORT: the AI that ran the Feature Audit skill fills this object in. */", "/* END REPORT */", "/* CATALOG: generated from FEATURES.md. */", "/* END CATALOG */" })
        {
            Assert.Contains(marker, template);
        }
        Assert.Contains("content=\"default-src 'none';", template, "Its security policy forbids loading anything.");
        Assert.DoesNotMatchRegex(new Regex("(src|href)=\"https?://(?!bitfabric\\.co)"), template, "It loads nothing from the internet.");
    }

    /// <summary>The fit check the skill offers at its end asks bit Fabric's public MCP server, at its Production address, by its two tools' names.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheFeatureAuditSkill_Should_AskThePublicMcpServerForTheFitCheck()
    {
        var instructions = File.ReadAllText(Path.Combine(FeatureAuditSkill(), "SKILL.md"));

        Assert.Contains(PublicMcp.Address(new Uri("https://api.bitfabric.co")), instructions, "The fit check connects to the public MCP server's Production address.");
        foreach (var tool in new[] { PublicMcp.EvaluateToolName, PublicMcp.AskToolName })
        {
            Assert.Contains($"`{tool}`", instructions, $"The fit check calls {tool} by its name.");
        }
    }

    /// <summary>
    /// The fit check weighs the same three ways to build as the home page's prompt, where the project is now being one of
    /// them, and ends with a pick of one, never a verdict on bit Fabric alone (bitfabric-internal/specs/home-page.md, "An
    /// evaluating AI chooses between three ways to build", 2026-11-29; bitfoundation/bitfabric#310).
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheFeatureAuditSkillsFitCheck_Should_WeighTheThreeWays_AndEndWithAPick()
    {
        var instructions = File.ReadAllText(Path.Combine(FeatureAuditSkill(), "SKILL.md"));
        var fitCheck = instructions[instructions.IndexOf("## 7. The fit check", StringComparison.Ordinal)..];

        foreach (var words in new[]
        {
            "on a hosted AI builder (such as Lovable, Bolt or Replit), as code their own AI keeps building by itself, or on bit Fabric",
            "Where the project is now is one of the three.", "make it as a skeptical reviewer, not a salesperson",
            "The user's AI does the building, often with several agents at once, and the user only checks the result. Never picture a developer or a team doing the work.",
            "**Weigh the three**", "without them being a developer or hiring one;",
            "which of the gaps you found each way closes", "Put each cost or limit of one beside what the other two do in the same case.",
            "**Give your pick** in under 250 words, in words a fairly non-technical person can follow: what holds and what doesn't for each of the three, then one of them, and why."
        })
        {
            Assert.Contains(words, fitCheck);
        }

        foreach (var words in new[] { "verdict", "doesn't fit", "a no is as useful", "skills", "stack" })
            Assert.DoesNotContain(words, fitCheck, StringComparison.OrdinalIgnoreCase, $"The fit check says nothing of \"{words}\".");
    }

    /// <summary>The skill's folder, found from the tests' own folder up to the repository's root.</summary>
    private static string FeatureAuditSkill()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var skill = Path.Combine(folder.FullName, "skills", "feature-audit");
            if (File.Exists(Path.Combine(skill, "SKILL.md")))
                return skill;
        }

        throw new DirectoryNotFoundException("The Feature Audit skill (skills/feature-audit) isn't in a folder above the tests.");
    }
}
