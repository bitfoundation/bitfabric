//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// Reads off the /diagnostic page the test has open which tenant the app shows, and which one the server answers it with.
/// </summary>
public static class DiagnosticPageTenantUtils
{
    public static async Task AssertTenant(IPage page, Guid tenantId)
    {
        // Patient enough for a WebAssembly app's first start.
        var patience = (float)TimeSpan.FromMinutes(2).TotalMilliseconds;
        var report = page.Locator(".report");

        await page.WaitForBlazorInteractive();

        await Assertions.Expect(page.Locator(".pairs .key:text-is('TenantId') + .value")).ToHaveTextAsync(tenantId.ToString(), new() { Timeout = patience });

        // The page asks over http as it opens.
        await Assertions.Expect(report).ToContainTextAsync("Via: Http", new() { Timeout = patience });
        await Assertions.Expect(report).ToContainTextAsync($"TenantId: {tenantId}");
        //#if (signalR == true)

        // Pressed again until the app's connection is up, which a page just opened may still be making.
        var deadline = DateTimeOffset.UtcNow.AddMilliseconds(patience);

        while (true)
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Ask over SignalR" }).ClickAsync();

            try
            {
                await Assertions.Expect(report).ToContainTextAsync("Via: SignalR", new() { Timeout = 5_000 });
                break;
            }
            catch (PlaywrightException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }

        await Assertions.Expect(report).ToContainTextAsync($"TenantId: {tenantId}");
        //#endif
    }
}
