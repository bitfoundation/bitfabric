//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's chrome in every design system: a click on one of its links or buttons reaches that one.</summary>
[TestClass, TestCategory("UITest")]
public class ChromeHitTargetsUITests : AppViewPageTest
{
    [TestMethod]
    public async Task EveryLinkAndButtonOfTheMenuAndTheAccountMenu_Should_BeWhatAClickOnItReaches()
    {
        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            foreach (var auth in new[] { "", "&auth=signedout" })
            {
                await OpenWorkbench("settings", $"?device=desktop-1536&design={design}{auth}");

                //#if (module == "Sales")
                Assert.AreEqual("", await CoveredTargets(Header), $"In {design}{auth}, these targets of the bar are under another one.");
                //#else
                Assert.AreEqual("", await CoveredTargets(SideMenu), $"In {design}{auth}, these nav panel targets are under another one.");
                //#endif

                await OpenAccountMenu();

                Assert.AreEqual("", await CoveredTargets(AccountMenu), $"In {design}{auth}, these account menu targets are under another one.");

                await CloseAccountMenu();
            }
        }
    }

    /// <summary>The targets in an area whose middle is another element's, such as a touch target that reaches past its own button.</summary>
    private static Task<string> CoveredTargets(ILocator area) => area.EvaluateAsync<string>("""
        area => [...area.querySelectorAll('a, button, [role=switch], [role=combobox]')]
            .filter(target => {
                const box = target.getBoundingClientRect();
                if (box.width === 0 || box.height === 0) return false;
                const hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                return hit !== null && target.contains(hit) === false && hit.contains(target) === false;
            })
            .map(target => (target.getAttribute('aria-label') || target.textContent || '').trim())
            .join(', ')
        """);
}
