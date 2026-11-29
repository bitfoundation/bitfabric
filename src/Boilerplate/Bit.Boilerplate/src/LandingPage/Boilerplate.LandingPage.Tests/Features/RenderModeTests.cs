namespace Boilerplate.LandingPage.Tests.Features;

/// <summary>
/// Development runs the landing page on Blazor Server, as it does the app, so an edit shows without a WebAssembly
/// build; the deployed environments run it on WebAssembly. Blazor writes the render mode into the page's
/// <c>&lt;!--Blazor:{"type":...}--&gt;</c> boot markers, which is what a browser starts the page from.
/// </summary>
[TestClass]
public class RenderModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task InDevelopment_ThePage_Should_RunOnBlazorServer()
    {
        var html = await HomePageIn("Development");

        Assert.Contains("<!--Blazor:{\"type\":\"server\"", html, "Development runs the landing page on WebAssembly.");
        Assert.DoesNotContain("\"type\":\"webassembly\"", html);
    }

    [TestMethod]
    public async Task InProduction_ThePage_Should_RunOnWebAssembly()
    {
        var html = await HomePageIn("Production");

        Assert.Contains("<!--Blazor:{\"type\":\"webassembly\"", html, "Production no longer runs the landing page on WebAssembly.");
        Assert.DoesNotContain("\"type\":\"server\"", html);
    }

    private async Task<string> HomePageIn(string environment)
    {
        await using var server = await new LandingTestServer().Start(environment: environment);
        using var client = server.CreateClient();

        return await client.GetStringAsync(LandingSites.All[0].Path, TestContext.CancellationToken);
    }
}
