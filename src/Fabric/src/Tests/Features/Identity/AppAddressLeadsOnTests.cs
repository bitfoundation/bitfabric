using System.Text.RegularExpressions;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The app's address alone leads to the projects of whoever is signed in, and to the sign-in page, which returns there, for
/// anyone else. Prerendered, like the deployments.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AppAddressLeadsOnTests : AppPageTest
{
    [TestMethod]
    public async Task AppAddressLeadsOn()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(cancellationToken);

        var start = await Context.APIRequest.GetAsync(server.WebAppAddress.ToString());
        Assert.AreEqual(200, start.Status, "The app's address fails when it is prerendered.");

        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PageUrls.SignIn)}\\?return-url={Regex.Escape(Uri.EscapeDataString(PageUrls.Projects))}$"));

        await TestUser.CreateAndSignIn(Page, server, cancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PageUrls.Projects)}$"));
    }
}
