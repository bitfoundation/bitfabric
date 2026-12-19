using Bit.Fabric.LandingPage.Client.Infrastructure;
namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The home page's fact-check band (bitfabric-internal/specs/home-page.md, "The AI evaluation"): folded, a line and a button;
/// open, the prompt a visitor copies into their own AI, with this site's addresses in it, and a button that opens the
/// assistant on the evaluation.
/// </summary>
public partial class HomePageUITests
{
    [TestMethod]
    public async Task AVisitor_Should_CopyThePromptForTheirOwnAI_OrAskTheAssistant()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var band = Page.Locator(".afc");
        await Expect(band.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.AppHomeFactCheckTitle })).ToBeVisibleAsync();
        await Expect(band.Locator(".afc-how")).ToBeHiddenAsync();

        await band.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AppHomeFactCheckShowHow }).ClickAsync();

        var prompt = band.Locator(".afc-prompt-text");
        // bit Fabric's public MCP server first, with its two tools, and the whole site only when the AI can't call it
        await Expect(prompt).ToContainTextAsync($"MCP server at {PublicMcp.Address(server.AppServer.ApiAppAddress)}, with no sign-in");
        await Expect(prompt).ToContainTextAsync(PublicMcp.EvaluateToolName);
        await Expect(prompt).ToContainTextAsync(PublicMcp.AskToolName);
        await Expect(prompt).ToContainTextAsync($"{server.Address.ToString().TrimEnd('/')}/llms-full.txt");
        await Expect(prompt).ToContainTextAsync($"{server.Address.ToString().TrimEnd('/')}{LandingRoutes.LlmsFull}.");

        // The prompt's llms-full.txt address opens the page that shows what the visitor's AI reads, in a new tab
        var file = prompt.GetByRole(AriaRole.Link, new() { Name = $"{server.Address.ToString().TrimEnd('/')}/llms-full.txt" });
        await Expect(file).ToHaveAttributeAsync("target", "_blank");
        await Expect(file).ToHaveAttributeAsync("href", new Regex($"{Regex.Escape(LandingRoutes.LlmsFull)}$"));

        // A common business fills in the prompt's blanks, and picking it again gives them back
        var pos = band.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AppHomeFactCheckPos });
        await pos.ClickAsync();
        await Expect(pos).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(prompt).ToContainTextAsync(LandingStrings.AppHomeFactCheckPosBusiness);
        await Expect(prompt).ToContainTextAsync(LandingStrings.AppHomeFactCheckPosNeeds);

        await pos.ClickAsync();
        await Expect(prompt).Not.ToContainTextAsync(LandingStrings.AppHomeFactCheckPosNeeds);
        await Expect(prompt).ToContainTextAsync("[");

        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await band.GetByRole(AriaRole.Button, new() { Name = LandingStrings.Copy }).ClickAsync();
        await Expect(band.GetByRole(AriaRole.Button, new() { Name = LandingStrings.Copied })).ToBeVisibleAsync();
        var copied = await Page.EvaluateAsync<string>("() => navigator.clipboard.readText()");
        Assert.Contains(PublicMcp.Address(server.AppServer.ApiAppAddress), copied, "The copied prompt sends the AI to the MCP server first.");
        Assert.Contains("/llms-full.txt", copied);

        // The assistant opens with the visitor's first message: an evaluation of bit Fabric for their business
        await band.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AppHomeFactCheckAskAssistant }).ClickAsync();
        await Expect(Page.GetByText(LandingStrings.AppHomeFactCheckChatPrompt)).ToBeVisibleAsync(new() { Timeout = 30_000 });
    }
}
