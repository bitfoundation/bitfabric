namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The widths of the frame around the pages are counted in the text's size, so with the browser's own text size raised it
/// folds rather than pushing the account menu, or that menu's switches, out of the window.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TheFrameFollowsTheTextSizeTests : AppPageTest
{
    [TestMethod]
    [DataRow(1280, 32)]
    [DataRow(960, 32)]
    [DataRow(360, 32)]
    public async Task InLargeText_TheAccountMenu_Should_StayInTheWindow(int width, int textSize)
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(width, 800);
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);

        var browser = await Context.NewCDPSessionAsync(Page);
        await browser.SendAsync("Page.setFontSizes", new() { ["fontSizes"] = new Dictionary<string, object> { ["standard"] = textSize, ["fixed"] = textSize } });
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var menuButton = Page.Locator("header .app-menu .bit-drm-btn").First;
        await Expect(menuButton).ToBeVisibleAsync();
        var button = (await menuButton.BoundingBoxAsync())!;
        Assert.IsTrue(button.X >= -1 && button.X + button.Width <= width + 1, $"The account button stands from {button.X} to {button.X + button.Width} in a window {width} wide.");

        await menuButton.ClickAsync();
        var menu = Page.Locator(".app-menu-card");
        await Expect(menu.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true })).ToBeVisibleAsync();
        Assert.AreEqual("", await menu.EvaluateAsync<string>("""
            menu => {
                const { left, right } = menu.getBoundingClientRect();
                return [...menu.querySelectorAll('button, [role=switch], [role=radio]')].filter(control => {
                    const box = control.getBoundingClientRect();
                    return control.closest('[inert]') === null && box.width > 0 && (box.left < left - 1 || box.right > right + 1);
                }).map(control => control.ariaLabel ?? control.title ?? control.textContent.trim()).join(', ');
            }
            """), "These stand outside the account menu.");
    }
}
