using Bit.Fabric.LandingPage.Client.Infrastructure;
namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageUITests
{
    /// <summary>
    /// The wizard's answers stay with the visitor: through another language, which is also kept for the next visit, and
    /// through "Get started", which leads to the page they are on. The picked computer comes back with a reload.
    /// </summary>
    [TestMethod]
    public async Task TheAnswers_Should_Stay_ThroughAnotherLanguage_GetStarted_AndAReload()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.Address, $"/en-US{LandingRoutes.NewProject}?step=3").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // Mac, then Linux: whatever computer runs the test, at least one of them isn't the one the page took from the browser
        await PickComputer(LandingStrings.NewProjectMac);
        await PickComputer(LandingStrings.NewProjectLinux);
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?computer=linux&step=3$"));

        await PickLanguage("Deutsch");
        await Expect(Page).ToHaveURLAsync(new Regex($@"/de-DE{LandingRoutes.NewProject}\?computer=linux&step=3$"));
        await Page.WaitForBlazorInteractive();
        await ExpectLinuxPicked();

        await Page.Locator(".top-bar").GetByRole(AriaRole.Link, new() { Name = InGerman(nameof(LandingStrings.AppHomeGetStarted)) }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?computer=linux&step=3$"));

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await ExpectLinuxPicked();

        // An address without a language opens in the picked one, and a section stays through the next pick
        await Page.GotoAsync(new Uri(server.Address, $"{LandingRoutes.Pricing}#questions").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(Page).ToHaveURLAsync(new Regex($"/de-DE{LandingRoutes.Pricing}#questions$"));
        await Page.WaitForBlazorInteractive();
        await PickLanguage("svenska");
        await Expect(Page).ToHaveURLAsync(new Regex($"/sv-SE{LandingRoutes.Pricing}#questions$"));

        async Task ExpectLinuxPicked()
        {
            var linux = Page.GetByRole(AriaRole.Radio, new() { Name = InGerman(nameof(LandingStrings.NewProjectLinux)), Exact = true });
            await Expect(linux).ToBeCheckedAsync();
        }

        static string InGerman(string key) => LandingStrings.ResourceManager.GetString(key, new CultureInfo("de-DE"))!;
    }

    /// <summary>A browser that refuses the clipboard leaves the wizard as it is, and an error stays on the page it happened on.</summary>
    [TestMethod]
    public async Task ARefusedCopy_Should_LeaveThePage_AndAnError_Should_LeaveWithIt()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.AddInitScriptAsync("""
            navigator.clipboard.writeText = () => Promise.reject(new DOMException('Write permission denied.', 'NotAllowedError'));
            document.execCommand = () => false;
            // The page of a section scrolls to it as it comes, which nothing on it handles
            Element.prototype.scrollIntoView = () => { throw new Error('Refused'); };
            """);
        // Only a phone offers to copy the page's own address
        await Page.SetViewportSizeAsync(390, 850);
        await Page.GotoAsync(new Uri(server.Address, $"/en-US{LandingRoutes.NewProject}?name=CoffeeShop&step=4").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = LandingStrings.NewProjectCopyLink }).ClickAsync();
        await Page.WaitForTimeoutAsync(500);
        await Expect(LineToCopy).ToContainTextAsync("new CoffeeShop");

        await Page.EvaluateAsync($$"""
            () => {
                const link = document.createElement('a');
                link.href = '/en-US{{LandingRoutes.Pricing}}#questions';
                document.querySelector('main').append(link);
                link.click();
            }
            """);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.ErrorPageTitle })).ToBeVisibleAsync();

        await Page.GoBackAsync();
        await Expect(LineToCopy).ToContainTextAsync("new CoffeeShop");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.ErrorPageTitle })).ToBeHiddenAsync();
    }

    private async Task PickLanguage(string name)
    {
        await Page.Locator(".top-bar .end button[aria-haspopup]").First.ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true }).ClickAsync();
    }
}
