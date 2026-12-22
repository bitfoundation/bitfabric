namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>The app's chrome in a view: a click on one of its links or buttons reaches that one.</summary>
[TestClass, TestCategory("UITest")]
public class ChromeHitTargetsUITests : AppViewPageTest
{
    [TestMethod]
    public async Task EveryLinkAndButtonOfTheTopBarAndTheAccountMenu_Should_BeWhatAClickOnItReaches()
    {
        foreach (var auth in new[] { "", "&auth=signedout" })
        {
            await OpenWorkbench("settings", $"?device=desktop-1536{auth}");

            Assert.AreEqual("", await CoveredTargets(Header), $"With {auth}, these targets of the top bar are under another one.");

            await OpenAccountMenu();

            Assert.AreEqual("", await CoveredTargets(AccountMenu), $"With {auth}, these targets of the account menu are under another one.");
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
