using System.Text.Json;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /pricing, /pricing.txt and /about as a visitor, a crawler and an AI agent read them (bitfabric-internal/specs/home-page.md,
/// "The pricing and trust pages" and "The About page", 2026-11-19): the price of every plan, and the version of the app.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>What no JSON-LD of the site may carry: a placeholder, a rating or review there are none of, or an offer, whose
    /// price of 0 would read as the whole thing being free (bitfabric-internal/.agents/product-marketing.md, Claims).</summary>
    private static readonly string[] MadeUp = ["PLACEHOLDER", "aggregateRating", "review", "offers", "price", "iso6523Code"];

    /// <summary>
    /// The price a visitor acts on, and the one their AI reads: every plan's name and price, in the prerendered /pricing and in
    /// /pricing.txt, and no offer in the page's JSON-LD that a search result would show as a price.
    /// </summary>
    [TestMethod]
    public async Task ThePricingPage_AndItsMarkdown_Should_ShowEveryPlansPrice()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        var origin = server.Address.ToString().TrimEnd('/');
        var localizer = server.App.Services.GetRequiredService<IStringLocalizer<LandingStrings>>();
        var plans = AppPricing.Plans(localizer);
        Assert.IsNotEmpty(plans);

        var html = await GetPage(server, Googlebot, $"/en-US{LandingRoutes.Pricing}");

        using var client = NoRedirectClient(server);
        using var response = await client.GetAsync(AppPricing.MarkdownUrl, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNotNull(response.Content.Headers.ContentType);
        Assert.AreEqual("text/plain", response.Content.Headers.ContentType.MediaType);
        var markdown = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        foreach (var plan in plans)
        {
            Assert.IsTrue(Contains(html, plan.Name) && Contains(html, plan.Price), $"/pricing shows the {plan.Name} plan's price, {plan.Price}.");
            Assert.IsTrue(Contains(markdown, plan.Name) && Contains(markdown, plan.Price), $"/pricing.txt gives the {plan.Name} plan's price, {plan.Price}.");
        }

        // What a month of the trial costs is an amount of AppPricing in the sentence
        var trial = localizer[nameof(LandingStrings.PricingPlanCoreTrial), AppPricing.Euros(0)].Value;
        Assert.Contains("€0", trial);
        Assert.IsTrue(Contains(html, trial), "/pricing says what trying the monitoring costs.");

        using var document = JsonDocument.Parse(JsonLdOf(html));
        AssertJsonLdOfAPage(document, origin, LandingRoutes.Pricing, "WebPage", "BreadcrumbList");
    }

    /// <summary>The page's JSON-LD: its nodes' types in order, nothing made up, and the breadcrumb from the home page to it.</summary>
    private static JsonElement[] AssertJsonLdOfAPage(JsonDocument document, string origin, string page, params string[] types)
    {
        var json = document.RootElement.GetRawText();
        foreach (var word in MadeUp)
        {
            Assert.DoesNotContain(word, json, $"The JSON-LD of {page} has no \"{word}\".");
        }

        var graph = document.RootElement.GetProperty("@graph").EnumerateArray().ToArray();
        Assert.AreSequenceEqual(types, graph.Select(node => node.GetProperty("@type").GetString()!).ToArray());

        var webPage = graph.Single(node => node.GetProperty("@type").GetString() is "WebPage" or "AboutPage");
        Assert.AreEqual($"{origin}/en-US{page}", webPage.GetProperty("url").GetString());
        Assert.AreEqual("en-US", webPage.GetProperty("inLanguage").GetString());

        var crumbs = graph.Single(node => node.GetProperty("@type").GetString() == "BreadcrumbList").GetProperty("itemListElement").EnumerateArray()
            .Select(crumb => crumb.GetProperty("item").GetString()).ToArray();
        Assert.AreSequenceEqual(new[] { $"{origin}/en-US/", $"{origin}/en-US{page}" }, crumbs);

        return graph;
    }
}
