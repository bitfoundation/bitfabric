namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A page opened inside the app puts the focus on its heading, so a screen reader reads it and the keyboard goes on from
/// there rather than from the menu before it.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class APageThatOpensHasTheFocusTests : AppPageTest
{
    [TestMethod]
    public async Task ThePagesHeading_Should_HaveTheFocus()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await (await TestUser.Create(server, TestContext.CancellationToken)).SignIn(Page, server);

        await Page.GoToInApp(PageUrls.ManageMyTenants);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.CreateNewTenant })).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("Tab");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.activeElement.closest('main, .page-title') !== null && document.activeElement.closest('nav, .nav-panel') === null"), "The next Tab is outside the page.");
    }
}
