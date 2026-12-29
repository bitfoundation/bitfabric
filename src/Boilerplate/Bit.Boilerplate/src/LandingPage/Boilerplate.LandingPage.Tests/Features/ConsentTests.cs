using System.Collections.Concurrent;
using System.Text;
using Microsoft.Playwright;
using Boilerplate.LandingPage.Client.Resources;

namespace Boilerplate.LandingPage.Tests.Features;

[TestClass]
public class ConsentTests
{
    /// <summary>
    /// What the banner promises: refused, no page view or click leaves the browser and nothing in it recognizes the visitor,
    /// agreed, they do, and taken back, they stop and the ids are gone. The telemetry's address is a route of the test's own,
    /// which keeps what is sent.
    /// </summary>
    [TestMethod]
    public async Task Statistics_Should_WaitForConsent()
    {
        var sent = new ConcurrentQueue<string>();
        await using var landing = await new LandingTestServer().Start(before: builder => builder.Configuration["Belemetry:OtlpEndpoint"] = "https://otlp.example.invalid");

        using var playwright = await Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();
        await page.RouteAsync("https://otlp.example.invalid/**", async route =>
        {
            sent.Enqueue(Encoding.UTF8.GetString(route.Request.PostDataBuffer ?? []));
            await route.FulfillAsync(new() { Status = 200, Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*", ["Access-Control-Allow-Headers"] = "*" } });
        });

        await page.GotoAsync(new Uri(landing.Address, LandingSites.All[0].Path).ToString());

        await page.GetByRole(AriaRole.Button, new() { Name = LandingStrings.ConsentReject }).ClickAsync(new() { Timeout = 60_000 });
        await AssertFollowed(false, "Refused");

        await SetStatistics(true);
        await AssertFollowed(true, "Agreed");

        await SetStatistics(false);
        await AssertFollowed(false, "Taken back");

        async Task SetStatistics(bool allowed)
        {
            await page.Locator(".lp-footer").GetByRole(AriaRole.Button, new() { Name = LandingStrings.PrivacySettings }).ClickAsync();
            var statistics = page.Locator(".lp-consent").GetByRole(AriaRole.Switch);
            await Assertions.Expect(statistics).ToBeCheckedAsync(new() { Checked = allowed is false });
            await statistics.ClickAsync();
            await Assertions.Expect(statistics).ToBeCheckedAsync(new() { Checked = allowed });
            await page.Locator(".lp-consent").GetByRole(AriaRole.Button, new() { Name = LandingStrings.ConsentSave }).ClickAsync();
            await Assertions.Expect(page.Locator(".lp-consent")).ToHaveCountAsync(0);
        }

        async Task AssertFollowed(bool followed, string answer)
        {
            await Flush();
            if (followed is false)
                await page.WaitForTimeoutAsync(3_000);
            sent.Clear();

            foreach (var path in new[] { "/terms", "/privacy" })
            {
                await page.Locator($".lp-footer a[href$='{path}']").ClickAsync();
                await page.WaitForURLAsync($"**{path}");
            }

            await Flush();
            if (followed is false)
                await page.WaitForTimeoutAsync(3_000);

            for (var i = 0; followed && i < 60 && (Sent("browser.page_view") && Sent("browser.user_interaction")) is false; i++)
            {
                await page.WaitForTimeoutAsync(500);
                await Flush();
            }

            var ids = await page.EvaluateAsync<string[]>("() => [['bit-belemetry-pseudo-id', localStorage], ['bit-belemetry-session', sessionStorage]].filter(([key, storage]) => storage.getItem(key) !== null).map(([key]) => key)");
            Assert.AreEqual(followed, Sent("browser.page_view"), $"{answer}: page views");
            Assert.AreEqual(followed, Sent("browser.user_interaction"), $"{answer}: clicks");
            Assert.AreEqual(followed, ids.Length > 0, $"{answer}: ids in the browser: {string.Join(", ", ids)}");
        }

        bool Sent(string name) => sent.Any(body => body.Contains(name, StringComparison.Ordinal));

        // The page's script keeps what it sends for a few seconds otherwise
        async Task Flush()
        {
            await page.EvaluateAsync("() => window.BitBelemetry?.flush?.()");
        }
    }
}
