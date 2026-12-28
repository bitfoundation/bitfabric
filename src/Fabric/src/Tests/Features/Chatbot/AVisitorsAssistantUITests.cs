using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.Server.Api.Features.Evaluation;
using Microsoft.Extensions.AI;
using static Bit.Fabric.Tests.Features.Chatbot.TestVoiceCall;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>
/// The assistant as the site's and the app's own chat reach it, so what they really send is what is tested. DoNotParallelize:
/// the site runs as Production, on WebAssembly, and the environment is one value for the whole test process.
/// </summary>
[TestClass, TestCategory("UITest"), DoNotParallelize]
public class AVisitorsAssistantUITests : AppPageTest
{
    /// <summary>What only the app's own client answers (See AppClientCoordinator), and the form only its panel draws.</summary>
    private static readonly string[] appOnlyTools = ["NavigateToPage", "ShowSignInModal", "SetApplicationCulture", "SetApplicationTheme", "CheckLastError", "ClearAppFiles", "RequestHumanFollowUp"];

    [TestMethod]
    public async Task AVisitorsCallOnTheSite_Should_ShowWhatItsToolsShow()
    {
        var realtime = new TestRealtimeCallClient();
        await using var server = await StartSite(new TestChatClient(), realtime);
        await using var context = await NewBrowserContextWithMicrophone(server.AppServer, TimeSpan.FromSeconds(1));

        var panel = await OpenPanel(await context.NewPageAsync(), new Uri(server.Address, LandingRoutes.Features));

        await AssertTheCallShowsSuggestions(panel, LandingStrings.AiChatPanelStartVoiceCall, realtime);
    }

    [TestMethod]
    public async Task AVisitorsCallInTheApp_Should_ShowWhatItsToolsShow()
    {
        var realtime = new TestRealtimeCallClient();

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestServices: services => ConfigureAssistant(services, new TestChatClient(), realtime), configureTestConfiguration: ConfigureAI)
                    .Start(TestContext.CancellationToken);

        await using var context = await NewBrowserContextWithMicrophone(server, TimeSpan.FromSeconds(1));

        var panel = await OpenPanel(await context.NewPageAsync(), new Uri(server.WebAppAddress, PageUrls.About));

        await AssertTheCallShowsSuggestions(panel, AppStrings.AiChatPanelStartVoiceCall, realtime);
    }

    /// <summary>
    /// Neither the site's chat nor its voice call offers a tool only the app carries out, and both tell the model where a
    /// person is reached instead.
    /// </summary>
    [TestMethod]
    public async Task TheSitesAssistant_Should_BeOfferedOnlyWhatTheSiteCanDo()
    {
        var chatClient = new TestChatClient();
        var realtime = new TestRealtimeCallClient();
        await using var server = await StartSite(chatClient, realtime);
        await using var context = await NewBrowserContextWithMicrophone(server.AppServer, TimeSpan.FromSeconds(1));

        var panel = await OpenPanel(await context.NewPageAsync(), new Uri(server.Address, LandingRoutes.Features));

        await Ask(panel, "I want to talk to a person");
        await Expect(panel.GetByText("Hi, how can I help?")).ToBeVisibleAsync();

        var session = (await StartCall(panel, LandingStrings.AiChatPanelStartVoiceCall, realtime)).Session;

        var inTheChat = chatClient.LastStreamingOptions!.Tools!.Select(tool => tool.Name).Intersect(appOnlyTools).ToArray();
        var inTheCall = session["tools"]!.AsArray().Select(tool => (string)tool!["name"]!).Intersect(appOnlyTools).ToArray();

        var toldInTheChat = string.Join("\n", chatClient.ReceivedConversations[^1].Where(message => message.Role == ChatRole.System).Select(message => message.Text));

        Assert.IsTrue(inTheChat.Length is 0 && inTheCall.Length is 0, $"Offered on the site, in the chat: [{string.Join(", ", inTheChat)}], in the call: [{string.Join(", ", inTheCall)}].");
        Assert.Contains("info@bitplatform.dev", toldInTheChat, "The chat isn't told where a person is reached.");
        Assert.Contains("info@bitplatform.dev", (string)session["instructions"]!, "The call isn't told where a person is reached.");
    }

    private async Task AssertTheCallShowsSuggestions(ILocator panel, string startVoiceCall, TestRealtimeCallClient realtime)
    {
        var call = await StartCall(panel, startVoiceCall, realtime);

        await call.Sideband.Receive(ResponseDone(FunctionCall("call-1", "ShowFollowUpSuggestions", """{"suggestions":["What does it cost?","Is it open source?","Can I self-host it?"]}""")));

        var result = await call.Sideband.NextToolResult(TestContext.CancellationToken);

        Assert.AreEqual("The suggestions are shown to the user.", $"{result["item"]!["output"]}".Trim('"'), "The call missed the visitor's connection.");
        await Expect(panel.GetByText("Is it open source?")).ToBeVisibleAsync();
    }

    /// <summary>Starts a call as the user does, and returns it once the server opened it.</summary>
    private async Task<TestRealtimeCall> StartCall(ILocator panel, string startVoiceCall, TestRealtimeCallClient realtime)
    {
        await panel.GetByRole(AriaRole.Button, new() { Name = startVoiceCall, Exact = true }).ClickAsync();

        for (var tries = 0; realtime.Calls.Count is 0; tries++)
        {
            Assert.IsLessThan(120, tries, "The call never reached the server.");
            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }

        return realtime.Calls.Single();
    }

    private async Task<ILocator> OpenPanel(IPage page, Uri address)
    {
        await page.GotoAsync(address.ToString());
        await page.WaitForBlazorInteractive();
        await page.Locator(".open-panel-button").ClickAsync();

        var panel = page.Locator(".panel-cnt");
        await Expect(panel.Locator("textarea").Last).ToBeVisibleAsync(new() { Timeout = 30_000 });

        return panel;
    }

    private static async Task Ask(ILocator panel, string question)
    {
        await panel.Locator("textarea").Last.FillAsync(question);
        await panel.Locator("textarea").Last.PressAsync("Enter");
    }

    private async Task<LandingTestServer> StartSite(TestChatClient chatClient, TestRealtimeCallClient realtime)
    {
        var server = new LandingTestServer(environmentName: Environments.Production);

        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly),
                           configureTestAppConfiguration: ConfigureAI, configureTestAppServices: services => ConfigureAssistant(services, chatClient, realtime))
                    .Start(TestContext.CancellationToken);

        return server;
    }

    private static void ConfigureAI(ConfigurationManager configuration) => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";

    private static void ConfigureAssistant(IServiceCollection services, TestChatClient chatClient, TestRealtimeCallClient realtime)
    {
        services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient));
        ReplaceTheProvider(services, realtime);
        services.AddHttpClient(SiteContent.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new StandInSite());
    }

    /// <summary>The site's pages and the license, which no test here is about.</summary>
    private sealed class StandInSite : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Stood in.") });
    }
}
