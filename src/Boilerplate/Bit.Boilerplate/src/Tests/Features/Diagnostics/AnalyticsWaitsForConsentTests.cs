//+:cnd:noEmit
using System.Collections.Concurrent;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass, TestCategory("UITest"), Retry(2)]
public class AnalyticsWaitsForConsentTests : AppPageTest
{
    /// <summary>Belemetry's browser storage that carries an id: the pseudonymous device, the session, and the signed-in user.</summary>
    private const string IdentifyingStorageScript =
        "() => [['bit-belemetry-pseudo-id', localStorage], ['bit-belemetry-session', sessionStorage], ['bit-belemetry-user-id', sessionStorage]]" +
        ".filter(([key, storage]) => storage.getItem(key) !== null).map(([key]) => key)";

    /// <summary>
    /// The Analytics consent of Settings > Privacy is the customer's answer under GDPR: refused, nothing on the device
    /// recognizes the visitor between visits and no page view leaves it; granted, they do; withdrawn, the ids written while
    /// it stood are taken away rather than left unused. The collectors are Playwright routes answering 200, so only what the
    /// page sends is observed. AppPageTest refuses the consent banner before the app opens, so the journey starts refused,
    /// and the walks between pages are in-app navigations, since a document load would refuse again.
    /// </summary>
    [TestMethod]
    public async Task AnalyticsWaitsForConsent()
    {
        //#if (appInsights == true)
        var pageViews = new ConcurrentQueue<string>();

        await Context.RouteAsync("https://ingestion.example.invalid/**", async route =>
        {
            if (route.Request.PostData is { Length: > 0 } body)
            {
                pageViews.Enqueue(body);
            }

            await route.FulfillAsync(new() { Status = 200, ContentType = "application/json", Body = """{"itemsReceived":1,"itemsAccepted":1,"errors":[]}""" });
        });
        //#endif
        await Context.RouteAsync("https://otlp.example.invalid/**", route => route.FulfillAsync(new() { Status = 200 }));

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Belemetry:OtlpEndpoint"] = "https://otlp.example.invalid";
            //#if (appInsights == true)
            configuration["ApplicationInsights:ConnectionString"] = "InstrumentationKey=8a1f9d4c-2b3e-4f5a-9c8d-7e6f5a4b3c2d;IngestionEndpoint=https://ingestion.example.invalid/";
            //#endif
        }).Start(TestContext.CancellationToken);

        var user = await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);

        // Analytics is only asked about once something that needs it is wired up (See ConsentService.AskableCategories).
        // Until then it stays refused for good, and the refused half is the whole journey.
        var analyticsIsAskable = ConsentService.AskableCategories.Contains(ConsentCategory.Analytics);

        if (analyticsIsAskable)
        {
            await Expect(await OpenPrivacySettings()).Not.ToBeCheckedAsync();
        }

        await WalkAboutAndTerms();
        await AssertNoIdentifyingStorage("With Analytics refused");
        //#if (appInsights == true)
        Assert.IsEmpty(pageViews.SelectMany(PageViewTagsOf), "With Analytics refused, page views leave the device.");
        //#endif

        if (analyticsIsAskable is false)
            return;

        var analytics = await OpenPrivacySettings();
        await analytics.ClickAsync();
        await Expect(analytics).ToBeCheckedAsync();
        //#if (appInsights == true)
        pageViews.Clear();
        //#endif

        await WalkAboutAndTerms();
        Assert.Contains("bit-belemetry-pseudo-id", await Page.EvaluateAsync<string[]>(IdentifyingStorageScript), "With Analytics granted, telemetry still can't tell one visit from the next.");
        //#if (appInsights == true)
        Assert.Contains(tags => tags.TryGetProperty("ai.user.authUserId", out var authUserId) && string.Equals(authUserId.GetString(), user.Id.ToString(), StringComparison.OrdinalIgnoreCase),
            pageViews.SelectMany(PageViewTagsOf), "With Analytics granted, no page view names the signed-in user.");
        //#endif

        analytics = await OpenPrivacySettings();
        await analytics.ClickAsync();
        await Expect(analytics).Not.ToBeCheckedAsync();

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(10);
        while ((await Page.EvaluateAsync<string[]>(IdentifyingStorageScript)).Length > 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Page.WaitForTimeoutAsync(250);
        }

        await AssertNoIdentifyingStorage("Once Analytics is withdrawn");
    }

    private async Task<ILocator> OpenPrivacySettings()
    {
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Privacy}");

        var analytics = Page.GetByRole(AriaRole.Switch, new() { Name = AppStrings.ConsentAnalytics });
        await Expect(analytics).ToBeVisibleAsync();

        return analytics;
    }

    /// <summary>About, then Terms, then the browser script's own flush - it batches for a few seconds otherwise.</summary>
    private async Task WalkAboutAndTerms()
    {
        await Page.GoToInApp(PageUrls.About);
        await Page.GoToInApp(PageUrls.Terms);

        await Page.EvaluateAsync("() => window.BitBelemetry?.flush?.()");
        await Page.WaitForTimeoutAsync(3_000);
    }

    private async Task AssertNoIdentifyingStorage(string when)
    {
        var identifying = await Page.EvaluateAsync<string[]>(IdentifyingStorageScript);

        Assert.IsEmpty(identifying, $"{when}, the device still holds {string.Join(", ", identifying)}.");
    }
    //#if (appInsights == true)

    /// <summary>The tags of each page view in a request to the ingestion endpoint, which takes a JSON array of envelopes.</summary>
    private static JsonElement[] PageViewTagsOf(string body)
    {
        using var envelopes = JsonDocument.Parse(body);

        return [.. envelopes.RootElement.EnumerateArray()
            .Where(envelope => envelope.GetProperty("name").GetString() is "Microsoft.ApplicationInsights.PageView")
            .Select(envelope => envelope.GetProperty("tags").Clone())];
    }
    //#endif
}
