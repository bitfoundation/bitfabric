namespace Bit.Fabric.E2ETests.Features.ErrorPages;

/// <summary>
/// NotFoundPage and NotAuthorizedPage as the app reaches them from inside, by its own navigation; the Web, Windows and
/// Android classes deriving from this decide where it runs.
/// </summary>
public abstract class ErrorPageTestsBase : AppTestBase
{
    /// <summary>
    /// Two segments: a single one matches the home page's <c>{culture?}</c>, which then replaces the address with
    /// <see cref="PageUrls.NotFound"/>'s.
    /// </summary>
    [TestMethod]
    public virtual async Task ARouteTheAppDoesNotHave_Should_OpenTheNotFoundPage()
    {
        var page = await OpenApp();
        await WaitUntilInteractive(page);

        await GoToWhenInteractive(page, $"{PageUrls.About}/e2e-route-that-does-not-exist");

        await Expect(page.GetByText(AppStrings.NotFoundText, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>A fresh app is signed out, and the settings need a signed in user.</summary>
    [TestMethod]
    public virtual async Task ASignedInOnlyPage_Should_OpenTheNotAuthorizedPage_WhenSignedOut()
    {
        var page = await OpenApp();
        await WaitUntilInteractive(page);

        await GoToWhenInteractive(page, PageUrls.Settings);

        await Expect(page.GetByText(AppStrings.YouAreNotAuthorized, new() { Exact = true })).ToBeVisibleAsync();
    }
}
