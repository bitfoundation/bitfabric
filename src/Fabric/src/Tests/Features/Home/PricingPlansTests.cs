namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The line between the Team plan and the Company plan, stated plainly in every language /pricing speaks: gross revenue plus
/// funding raised over the last 12 months, under €1 million, self-declared (bitfabric-internal/specs/product.md, Decisions,
/// 2026-11-29).
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class PricingPlansTests
{
    [TestMethod]
    [DataRow("en-US", "€1 million", "12 months", "turnover, not profit")]
    [DataRow("fa-IR", "۱ میلیون یورو", "۱۲ ماه", "گردش مالی، نه سود")]
    public void TheTeamPlan_Should_StateItsLine_InEveryPlaceThatNamesIt(string culture, string figure, string period, string grossNotProfit)
    {
        var cultureInfo = new CultureInfo(culture);
        string Text(string key) => AppStrings.ResourceManager.GetString(key, cultureInfo)!;

        foreach (var key in new[] { nameof(AppStrings.PricingPlanTeamAudience), nameof(AppStrings.PricingPlanCompanyAudience), nameof(AppStrings.PricingAnswerWhichPlan) })
        {
            Assert.Contains(figure, Text(key), $"{key} in {culture} names the figure.");
            Assert.Contains(period, Text(key), $"{key} in {culture} names the period.");
        }
        Assert.Contains(grossNotProfit, Text(nameof(AppStrings.PricingAnswerWhichPlan)), $"The answer in {culture} says it is turnover, not profit.");
    }
}
