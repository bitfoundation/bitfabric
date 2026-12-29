using System.Text.Json;

namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>
    /// The Feature Audit skill's report, filled the way an agent does (skills/feature-audit/SKILL.md, section 5): between gaps of
    /// equal weight, what protects people and their data comes first, and the page itself says who makes the skill and on whose
    /// terms the code was read, as the file is passed on without the chat.
    /// </summary>
    [TestMethod]
    public async Task AFeatureAuditReport_Should_PutSecurityFirst_BetweenEqualWeights_AndSayWhoMakesIt()
    {
        var template = File.ReadAllText(Path.Combine(HomePageSeoTests.FeatureAuditSkill(), "REPORT-TEMPLATE.html"));
        string[] missing = ["android-app", "server-side-checks", "migrations", "password-hashing", "privacy-policy"];
        var report = JsonSerializer.Serialize(new { project = "Your app", results = missing.ToDictionary(id => id, _ => new { status = "missing" }) });

        await Page.SetContentAsync(Regex.Replace(template, @"const REPORT = \{.*?\n\};", _ => $"const REPORT = {report};", RegexOptions.Singleline));

        await Expect(Page.Locator(".top10 .nm")).ToContainTextAsync(["Modern password hashing", "Database migrations", "Every action checked on the server", "Privacy policy", "Android app"]);
        await Expect(Page.Locator(".privacy")).ToContainTextAsync("on your AI provider's terms");
        await Expect(Page.Locator(".foot")).ToContainTextAsync("bit Fabric's Feature Audit skill");
    }
}
