namespace Bit.Fabric.E2ETests.Features.ErrorPages;

/// <summary>
/// In the browser the error pages are also what a visitor lands on from outside, through the CDN, which must keep the
/// status Server.Web answers with (src/Tests' ErrorPagesKeepStatusAndBodyTests checks Server.Web alone).
/// </summary>
[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebErrorPageTests : ErrorPageTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task ALinkToARouteTheAppDoesNotHave_Should_AnswerNotFound()
    {
        var response = await Page.GotoAsync(TestSite.Page("e2e-route-that-does-not-exist").ToString());

        Assert.AreEqual((int)HttpStatusCode.NotFound, response!.Status, $"{response.Url} answered {response.Status}.");
        await Expect(Page.GetByText(AppStrings.NotFoundText, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>The page says who may open it and takes the visitor back there once they have signed in.</summary>
    [TestMethod]
    public async Task ALinkToASignedInOnlyPage_Should_AnswerNotAuthorized_WhenSignedOut()
    {
        var response = await Page.GotoAsync(TestSite.Page(PageUrls.Settings).ToString());

        Assert.AreEqual((int)HttpStatusCode.Unauthorized, response!.Status, $"{response.Url} answered {response.Status}.");
        await Expect(Page.GetByText(AppStrings.YouAreNotAuthorized, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"return-url={Regex.Escape(Uri.EscapeDataString(PageUrls.Settings))}"));
    }
}
