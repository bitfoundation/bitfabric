//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>What every showcase page does alike in a view: it still scrolls without the app shell, and it turns right to left and dark and still fits the screen.</summary>
[TestClass, TestCategory("UITest")]
public class EveryShowcaseUITests : ShowcaseUITest
{
    /// <summary>Each page with a Persian text that shows when it has opened.</summary>
    private static readonly (string Key, string Text)[] pages =
    [
        ("theme", InCulture("fa-IR", nameof(WorkbenchStrings.ThemeHeading))),
        //#if (IsInsideProjectTemplate == true)
        ("buildings", InCulture("fa-IR", nameof(WorkbenchStrings.BuildingsHeading))),
        ("shifts", InCulture("fa-IR", nameof(WorkbenchStrings.ShiftsHeading))),
        //#endif
        ("assistant", InCulture("fa-IR", nameof(WorkbenchStrings.AssistantWelcomeTitle))),
        //#if (signalR == true)
        ("ai-chat", InCulture<AppStrings>("fa-IR", nameof(AppStrings.AiChatPanelPrompt2))),
        ("ai-chat-button", InCulture("fa-IR", nameof(WorkbenchStrings.AiChatButtonNeedsAnswer))),
        //#endif
        ("landing-minimal", InCulture<MinimalStrings>("fa-IR", nameof(MinimalStrings.HeroTitle)))
    ];

    [TestMethod]
    public async Task APageWithTheAppShellOff_Should_StillScroll()
    {
        await OpenWorkbench("theme", "?chrome=false");

        var heading = View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 1, Exact = true });

        await Expect(heading).ToBeInViewportAsync();

        await Page.Locator("iframe[data-pane-id='1']").HoverAsync();
        await Page.Mouse.WheelAsync(0, 1600);

        await Expect(heading).Not.ToBeInViewportAsync();
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task EveryPage_Should_TurnRightToLeftAndDarkAndStillFit()
    {
        foreach (var (page, text) in pages)
        {
            await OpenWorkbench(page, "?culture=fa-IR&theme=dark");

            await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
            await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
            await Expect(View().GetByText(text).Locator("visible=true").First).ToBeVisibleAsync();

            await ExpectNoSidewaysScroll();
        }
    }
}
