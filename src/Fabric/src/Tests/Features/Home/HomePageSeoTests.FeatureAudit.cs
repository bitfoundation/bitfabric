using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /feature-audit and the skill it installs, read from skills/feature-audit in this repository: the page installs exactly the
/// files the skill has, from where they are, and serves the QR code of its own address and its own share card; the report's
/// template keeps the contract the skill fills in, and the skill's fit check asks bit Fabric's public MCP server.
/// </summary>
public partial class HomePageSeoTests
{
    [TestMethod]
    public async Task TheFeatureAuditPage_Should_InstallExactlyTheFilesTheSkillHas()
    {
        await using var server = await StartPrerenderingServer();

        var html = await GetPage(server, Googlebot, $"/en-US{LandingRoutes.FeatureAudit}");

        // It installs exactly the skill's files, from where they are, and says how to run it
        var skill = FeatureAuditSkill();
        var files = Directory.GetFiles(skill).Select(Path.GetFileName).Where(file => file is not "README.md").Order().ToArray();
        Assert.AreSequenceEqual(AppFeatureAuditGuide.Files.Order().ToArray(), files, "The page installs every file the skill has, and only those.");
        var text = PlainText(html);
        // The open tab's, Claude Code's; the other agents' tab renders its own once it's opened
        Assert.Contains(AppFeatureAuditGuide.ShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), text, "The page gives the line that installs it on macOS and Linux.");
        Assert.Contains(AppFeatureAuditGuide.PowerShellLine(AppFeatureAuditGuide.ClaudeCodeFolder), text, "The page gives the line that installs it in Windows.");
        Assert.Contains(AppFeatureAuditGuide.RunLine, text);
        Assert.AreEqual("feature-audit", Match(File.ReadAllText(Path.Combine(skill, "SKILL.md")), @"(?m)^name: ([a-z-]+)\r?$"), $"\"{AppFeatureAuditGuide.RunLine}\" runs the skill by its name.");

        // The QR code is served, for any phone that scans it
        using var client = NoRedirectClient(server);
        using var qr = await client.GetAsync($"/{AppFeatureAuditGuide.QrImage}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, qr.StatusCode);

        // A link to it shows its own card where it is shared, not bit Fabric's
        var shared = await GetPage(server, TelegramBot, $"/en-US{LandingRoutes.FeatureAudit}");
        var card = Meta(Head(shared), "property", "og:image");
        Assert.IsNotNull(card, "The page names the picture its link shows.");
        Assert.EndsWith($"/{AppFeatureAuditGuide.ShareCard}", card, "The page shares its own card, not bit Fabric's.");
        using var picture = await client.GetAsync(card, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode);
        Assert.IsNotNull(picture.Content.Headers.ContentType, "The card has a type.");
        Assert.AreEqual("image/png", picture.Content.Headers.ContentType.MediaType);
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

    /// <summary>The skill's folder, found from the tests' own folder up to the repository's root.</summary>
    internal static string FeatureAuditSkill()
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
