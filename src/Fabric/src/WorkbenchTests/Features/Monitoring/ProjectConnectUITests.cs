using Bit.Fabric.WorkbenchTests.Features.Chrome;

namespace Bit.Fabric.WorkbenchTests.Features.Monitoring;

/// <summary>The add page's cases, and what the app's links to it open here.</summary>
[TestClass, TestCategory("UITest")]
public class ProjectConnectUITests : AppViewPageTest
{
    private const string PageKey = "project-connect";

    private ILocator Title => Page.Locator(".page-title").GetByRole(AriaRole.Heading, new() { Level = 1 });

    private ILocator NameField => Page.GetByLabel(AppStrings.MonitoringProjectName);

    private ILocator EnvironmentField => Page.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.MonitoringEnvironment, Exact = true });

    private ILocator Germany => Page.Locator(".regions li").Filter(new() { HasText = AppStrings.MonitoringLocationGermany });

    [TestMethod]
    public async Task AddAnEnvironment_Should_OpenTheFormOfItsProject()
    {
        await OpenPreview("project-ops", "?sw-project=brightcart");

        await Press(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringAddAnEnvironment }));

        await Expect(Title).ToHaveTextAsync(AddTo("Brightcart"));

        await Page.GetByPlaceholder("yourapp.com").FillAsync("preview.brightcart.shop");
        await Press(Button(AppStrings.MonitoringFindMyApp));

        await Expect(EnvironmentField).ToHaveValueAsync("");
        await Expect(NameField).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Joining_Should_PutTheEnvironmentInItsProject()
    {
        await OpenPreview(PageKey, "?sw-case=joining");

        await Expect(Title).ToHaveTextAsync(AddTo("Inkpad"));
        await Expect(EnvironmentField).ToHaveValueAsync("Test");
        await Expect(NameField).ToHaveCountAsync(0);

        await Press(Button(AppStrings.MonitoringContinueToApproval));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = Connected("Inkpad") })).ToBeVisibleAsync();

        await Press(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringOpenTheProject }));
        await Expect(Page.Locator("nav.environments .environment")).ToHaveCountAsync(2);
        await Expect(Page.Locator("nav.environments [aria-current='page']")).ToContainTextAsync("Test");
    }

    [TestMethod]
    public async Task Taken_Should_SayWhyTheApprovalDidNotStart()
    {
        await OpenPreview(PageKey, "?sw-case=taken");

        await Expect(Page.GetByText(string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringEnvironmentTaken, "Test"))).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppStrings.MonitoringConnectingDidNotFinish)).ToBeVisibleAsync();
        await Expect(Title).ToHaveTextAsync(AddTo("Inkpad"));
    }

    [TestMethod]
    public async Task Reconnecting_Should_MoveTheAppToTheAddressTyped()
    {
        await OpenPreview(PageKey, "?sw-case=reconnect-another-app");
        await Expect(Page.GetByText(string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringAnotherAppAtAddress, "Crewboard"))).ToBeVisibleAsync();

        await Page.GetByPlaceholder("yourapp.com").FillAsync("my.crewboard.app");
        await Press(Button(AppStrings.MonitoringFindMyApp));
        await Expect(Page.GetByText("crewboard.app\u2069")).ToBeVisibleAsync();

        await Press(Button(AppStrings.MonitoringContinueToApproval));
        await Press(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringOpenTheProject }));
        await Expect(Page.GetByText("my.crewboard.app").First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TryAgain_Should_LookForTheAddressAgainInItsProject()
    {
        await OpenPreview(PageKey, "?sw-case=callback-declined");

        await Expect(Page.GetByText(AppStrings.MonitoringApprovalDeclined)).ToBeVisibleAsync();
        await Press(Button(AppStrings.TryAgain));

        await Expect(Title).ToHaveTextAsync(AddTo("Inkpad"));
        await Expect(Button(AppStrings.MonitoringContinueToApproval)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task FinishingThatFails_Should_BeTheCallbackInTheErrorState()
    {
        await OpenPreview(PageKey, "?sw-case=callback&data=error");

        await Expect(Page.GetByText(AppStrings.MonitoringConnectingDidNotFinish)).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppStrings.TransientException)).ToBeVisibleAsync();

        await Press(Button(AppStrings.TryAgain));

        await Expect(Page.GetByPlaceholder("yourapp.com")).ToHaveValueAsync("taskbloom.app");
    }

    [TestMethod]
    public async Task Problems_Should_ShowAPartThatFailsAndALocationWithoutAnAnswer()
    {
        await OpenPreview(PageKey, "?sw-case=connected-problems");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = Connected("Brightcart") })).ToBeVisibleAsync();
        await Expect(Page.Locator(".regions li.tone-down").First).ToBeVisibleAsync();
        await Expect(Page.Locator(".part.tone-down").First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task NoReport_Should_KeepCheckingFromGermany_AndLeadToAProjectWithoutAReport()
    {
        await OpenPreview(PageKey, "?sw-case=connected-no-report");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = Connected("Parcelpoint") })).ToBeVisibleAsync();
        await Expect(Germany).ToContainTextAsync(AppStrings.MonitoringChecking);
        await Expect(Page.Locator(".part")).ToHaveCountAsync(0);

        await Press(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringOpenTheProject }));

        await Expect(Page.GetByText(AppStrings.MonitoringNoHealthReportYet)).ToBeVisibleAsync();
    }

    private static string AddTo(string project) => string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringAddAnEnvironmentTo, project);

    private static string Connected(string project) => string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringProjectIsConnected, project);
}
