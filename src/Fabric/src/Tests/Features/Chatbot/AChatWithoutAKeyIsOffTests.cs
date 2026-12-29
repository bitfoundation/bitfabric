using Bit.Fabric.Server.Api;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>With no key the chat answers nobody, so nothing offers it, whatever its switch says.</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AChatWithoutAKeyIsOffTests : AppPageTest
{
    [TestMethod]
    [DataRow("", FeatureAccess.Off)]
    [DataRow("fake-key-never-used-by-these-tests", FeatureAccess.Everyone)]
    public async Task TheChat_Should_BeOfferedOnlyWithAKey(string key, FeatureAccess expected)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["AI:OpenAI:ChatApiKey"] = key;
            configuration["AI:Anthropic:ChatApiKey"] = null;
        }).Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        Assert.AreEqual(expected, scope.ServiceProvider.GetRequiredService<ServerApiSettings>().FeatureSwitches.AiChat);

        // The whole app's values reach a visitor's app with the page.
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator(".open-panel-button")).ToHaveCountAsync(expected is FeatureAccess.Off ? 0 : 1);
    }
}
