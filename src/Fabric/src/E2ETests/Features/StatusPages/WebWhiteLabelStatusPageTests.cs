namespace Bit.Fabric.E2ETests.Features.StatusPages;

/// <summary>
/// The White-labeling card's demo (bitfabric-internal/specs/monitoring.md, White-labeling): the Admin panel demo's status
/// page on bit platform's own host name, with bit platform's brand and nothing of bit Fabric's. Production serves it, so
/// this only reads it.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebWhiteLabelStatusPageTests : AppPageTest
{
    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        // The team's host name has a certificate of its own, and a visitor's browser checks it.
        options.IgnoreHTTPSErrors = false;

        return options;
    }

    [TestMethod]
    public async Task TheTeamsOwnHostName_Should_ShowItsBrandAndNothingOfBitFabrics()
    {
        var address = TestSite.WhiteLabelStatusPage;

        var response = await Page.GotoAsync(address.ToString());

        Assert.IsNotNull(response);
        Assert.AreEqual(200, response.Status, $"{address} answered {response.Status}.");

        // The html as it came, which a link preview, a search engine and an AI read.
        var html = await response.TextAsync();

        Assert.Contains("--bit-clr-pri:#", html, $"{address} doesn't carry the team's color.");

        foreach (var mark in new[] { "https://bitfabric.co", "favicon.ico", "manifest.json", "content=\"bit Fabric\"", "bit-bswup", "bit.blazor.web", "bit-belemetry" })
        {
            Assert.DoesNotContain(mark, html, $"{address} carries bit Fabric's {mark}.");
        }

        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // What a visitor sees.
        Assert.DoesNotContain("bit Fabric", await Page.TitleAsync());
        await Assertions.Expect(Page.Locator("body")).Not.ToContainTextAsync("bit Fabric");
        await Assertions.Expect(Page.Locator("a[href*='//bitfabric.co']")).ToHaveCountAsync(0);

        var logo = Page.Locator(".team-logo img");
        await Assertions.Expect(logo).ToBeVisibleAsync();
        Assert.IsGreaterThan(0, await logo.EvaluateAsync<int>("img => img.naturalWidth"), "The team's logo doesn't load.");

        var registrations = await Page.EvaluateAsync<int>("() => navigator.serviceWorker ? navigator.serviceWorker.getRegistrations().then(r => r.length) : 0");
        Assert.AreEqual(0, registrations, "A service worker installed on the team's host name.");
    }

    /// <summary>The team's host name shows its status page alone: any other page of bit Fabric's goes to it.</summary>
    [TestMethod]
    public async Task TheTeamsOwnHostName_Should_ShowNoneOfBitFabricsOtherPages()
    {
        foreach (var path in new[] { "en-US/features", "en-US/sign-in", "en-US/not-found" })
        {
            var response = await Page.GotoAsync(new Uri(TestSite.WhiteLabelStatusPage, path).ToString());

            Assert.IsNotNull(response);
            Assert.AreEqual(200, response.Status, path);
            Assert.AreEqual(new Uri(TestSite.WhiteLabelStatusPage, "en-US/").ToString(), Page.Url, $"{path} didn't go to the status page.");
            await Assertions.Expect(Page.Locator("body")).Not.ToContainTextAsync("bit Fabric");
        }
    }
}
