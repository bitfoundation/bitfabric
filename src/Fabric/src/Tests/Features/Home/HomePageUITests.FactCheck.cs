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
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TourSkip }).ClickAsync();

        var band = Page.Locator(".afc");
        await Expect(band.GetByRole(AriaRole.Heading, new() { Name = AppStrings.AppHomeFactCheckTitle })).ToBeVisibleAsync();
        await Expect(band.Locator(".afc-how")).ToBeHiddenAsync();

        await band.GetByRole(AriaRole.Button, new() { Name = AppStrings.AppHomeFactCheckShowHow }).ClickAsync();

        var prompt = band.Locator(".afc-prompt-text");
        // bit Fabric's public MCP server first, with its two tools, and the whole site only when the AI can't call it
        await Expect(prompt).ToContainTextAsync($"MCP server at {PublicMcp.Address(server.ApiAppAddress)}, with no sign-in");
        await Expect(prompt).ToContainTextAsync(PublicMcp.EvaluateToolName);
        await Expect(prompt).ToContainTextAsync(PublicMcp.AskToolName);
        await Expect(prompt).ToContainTextAsync($"{server.WebAppAddress.ToString().TrimEnd('/')}/llms-full.txt");
        await Expect(prompt).ToContainTextAsync($"{server.WebAppAddress.ToString().TrimEnd('/')}{PageUrls.LlmsFull}.");

        // The prompt's llms-full.txt address opens the page that shows what the visitor's AI reads, in a new tab
        var file = prompt.GetByRole(AriaRole.Link, new() { Name = $"{server.WebAppAddress.ToString().TrimEnd('/')}/llms-full.txt" });
        await Expect(file).ToHaveAttributeAsync("target", "_blank");
        await Expect(file).ToHaveAttributeAsync("href", new Regex($"{Regex.Escape(PageUrls.LlmsFull)}$"));

        // A common business fills in the prompt's blanks, and picking it again gives them back
        var pos = band.GetByRole(AriaRole.Button, new() { Name = AppStrings.AppHomeFactCheckPos });
        await pos.ClickAsync();
        await Expect(pos).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(prompt).ToContainTextAsync(AppStrings.AppHomeFactCheckPosBusiness);
        await Expect(prompt).ToContainTextAsync(AppStrings.AppHomeFactCheckPosNeeds);

        await pos.ClickAsync();
        await Expect(prompt).Not.ToContainTextAsync(AppStrings.AppHomeFactCheckPosNeeds);
        await Expect(prompt).ToContainTextAsync("[");

        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await band.GetByRole(AriaRole.Button, new() { Name = AppStrings.Copy }).ClickAsync();
        await Expect(band.GetByRole(AriaRole.Button, new() { Name = AppStrings.Copied })).ToBeVisibleAsync();
        var copied = await Page.EvaluateAsync<string>("() => navigator.clipboard.readText()");
        Assert.Contains(PublicMcp.Address(server.ApiAppAddress), copied, "The copied prompt sends the AI to the MCP server first.");
        Assert.Contains("/llms-full.txt", copied);

        // The assistant opens with the visitor's first message: an evaluation of bit Fabric for their business
        await band.GetByRole(AriaRole.Button, new() { Name = AppStrings.AppHomeFactCheckAskAssistant }).ClickAsync();
        await Expect(Page.GetByText(AppStrings.AppHomeFactCheckChatPrompt)).ToBeVisibleAsync(new() { Timeout = 30_000 });
    }
}
