using Bit.Fabric.Workbench.Components.Pages.AppPages;
using Bit.Fabric.Workbench.Components.Pages.Site;
using Bit.Fabric.WorkbenchTests.Features.Chrome;

namespace Bit.Fabric.WorkbenchTests.Features.AppPages;

/// <summary>The app's error card on its own page: what a visitor sees of an error of each kind, alone on the screen as in the app, and what its buttons do there.</summary>
[TestClass, TestCategory("UITest")]
public class ErrorCardUITests : AppViewPageTest
{
    private ILocator Title => View().GetByRole(AriaRole.Alert).GetByText(AppStrings.SomethingWentWrong, new() { Exact = true });

    private ILocator Message => View().GetByText(AppStrings.TransientException, new() { Exact = true });

    private ILocator ExceptionDetails => View().GetByText(new Regex(@"(InvalidOperation|Transient)Exception: "));

    [TestMethod]
    public async Task AnErrorTheAppDoesNotKnow_Should_ShowTheCardAloneWithoutItsDetails()
    {
        await OpenWorkbench(ErrorCardHost.PageKey);

        await Expect(Title).ToBeInViewportAsync();
        await Expect(Header).ToHaveCountAsync(0);
        await Expect(Message).ToHaveCountAsync(0);
        await Expect(ExceptionDetails).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task AKnownError_Should_ShowItsMessageUntilTheVisitorGoesHome()
    {
        await OpenWorkbench(ErrorCardHost.PageKey);

        await PressInTheTools(WorkbenchStrings.ErrorCardKnown);
        await WaitForTheViewToReloadWith($"{WorkbenchScenario.SwitchQueryPrefix}{ErrorCardHost.ErrorSwitch}={ErrorCardHost.KnownError}");

        await Expect(Title).ToBeVisibleAsync();
        await Expect(Message).ToBeVisibleAsync();
        await Expect(ExceptionDetails).ToBeHiddenAsync();

        // The page fails again, as the one that brought the card did.
        await Press(CardButton(AppStrings.Recover));

        await Expect(Message).ToBeVisibleAsync();

        await Press(CardButton(AppStrings.Home));

        await ExpectTheViewOn(SitePageHost.HomeKey);
    }

    private ILocator CardButton(string name) => View().GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
