namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// bitfabric.co asks a visitor once whether they agree to usage analytics, the way the template's appInsights option does
/// (bitfabric-internal/specs/product.md, Decisions, 2026-12-01): page views and the ids that recognize a device go to
/// Application Insights only after a yes, while what needs no consent goes either way.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ConsentBannerUITests : AppPageTest
{
    protected override bool AnswersConsentBanner => false;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AFirstVisit_Should_AskAboutUsageAnalytics_AndKeepTheAnswer(bool agrees)
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var title = Page.GetByText(AppStrings.ConsentBannerTitle, new() { Exact = true });
        await Expect(title).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppStrings.ConsentBannerMessage)).ToBeVisibleAsync();

        // Both answers are one press of the same weight.
        await Page.GetByRole(AriaRole.Button, new() { Name = agrees ? AppStrings.Accept : AppStrings.Reject, Exact = true }).ClickAsync();

        await Expect(title).ToBeHiddenAsync();
        Assert.AreEqual($"{ConsentCategory.Analytics}={(agrees ? 1 : 0)}", await Page.EvaluateAsync<string>($"localStorage.getItem('{ConsentService.StorageKey}')"));
    }
}

/// <summary>
/// A first visit to the home page is offered its onboarding too, which waits for the consent banner's answer: on a phone
/// the tour's spotlight would sit over the banner, and two questions at once are one too many
/// (bitfabric-internal/specs/home-page.md, Decisions, 2026-12-01).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ConsentBannerAndOnboardingUITests : AppPageTest
{
    protected override bool AnswersConsentBanner => false;

    protected override bool SkipsHomeOnboarding => false;

    [TestMethod]
    public async Task TheHomePagesOnboarding_Should_WaitForTheConsentBannersAnswer()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var tour = Page.GetByRole(AriaRole.Heading, new() { Name = AppStrings.AppHomeSeeWhatSInItForYou, Exact = true });

        await Expect(Page.GetByText(AppStrings.ConsentBannerTitle, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(tour).ToBeHiddenAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Reject, Exact = true }).ClickAsync();

        await Expect(tour).ToBeVisibleAsync();
    }
}
