using System.Runtime.CompilerServices;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.Tests.Features.Chatbot;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // ITextToSpeechClient is still experimental.

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// bitfabric.co's assistant as Test and Production run it: on WebAssembly, with its libraries downloaded only when it's
/// reached for, under the site's security headers, which Development doesn't send. DoNotParallelize: the servers run as
/// Production, and the environment is one value for the whole test process.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2), DoNotParallelize]
public class LandingAssistantOnWebAssemblyTests : AppPageTest
{
    private const string Heard = "Which databases does bit Fabric support?";

    /// <summary>
    /// A tap opens the assistant before its libraries have arrived, with no hover to start their download first, and the
    /// site's own headers block nothing it does: its hub and the api, an image, an answer read aloud, dictation and a call.
    /// </summary>
    [TestMethod]
    public async Task TheAssistant_Should_OpenOnTheFirstTap_AndReachTheApiForEveryFeature()
    {
        var cancellationToken = TestContext.CancellationToken;
        var chatClient = new TestChatClient();
        var speechToText = new FakeSpeechToTextClient { Text = Heard };
        var textToSpeech = new WavTextToSpeechClient(await File.ReadAllBytesAsync(WriteToneWavFile(TimeSpan.FromSeconds(3)), cancellationToken));
        var realtime = new TestRealtimeCallClient();

        await using var server = new LandingTestServer(environmentName: Environments.Production);
        await server.Build(
            configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly),
            configureTestAppConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests",
            configureTestAppServices: services =>
            {
                services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient));
                speechToText.ReplaceIn(services);
                services.RemoveAll<ITextToSpeechClient>();
                services.AddSingleton<ITextToSpeechClient>(textToSpeech);
                TestVoiceCall.ReplaceTheProvider(services, realtime);
            }).Start(cancellationToken);

        var toneLength = TimeSpan.FromSeconds(1);
        await using var context = await NewBrowserContextWithMicrophone(server.AppServer, toneLength);

        await context.AddInitScriptAsync("""
            window.__cspViolations = [];
            document.addEventListener('securitypolicyviolation', e => e.disposition === 'enforce' && window.__cspViolations.push(`${e.effectiveDirective} blocked ${e.blockedURI}`));
            """);

        var page = await context.NewPageAsync();

        List<string> consoleErrors = [];
        page.Console += (_, message) =>
        {
            if (message.Type is not "error") return;

            lock (consoleErrors) consoleErrors.Add(message.Text);
            TestContext.WriteLine(message.Text);
        };

        await page.GotoAsync(new Uri(server.Address, LandingRoutes.Features).ToString());
        await page.WaitForBlazorInteractive();

        // A script's click, as a tap: no pointer rests on the button first to start the download
        await page.Locator(".open-panel-button").EvaluateAsync("button => button.click()");

        var panel = page.Locator(".panel-cnt");
        var messageBox = panel.Locator("textarea").First;
        await Expect(messageBox).ToBeVisibleAsync(new() { Timeout = 30_000 });

        // An image goes up as it's picked, and its thumbnail is the api's
        var fileChooser = await page.RunAndWaitForFileChooserAsync(() => panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelAttachImage, Exact = true }).ClickAsync());
        await fileChooser.SetFilesAsync(new FilePayload { Name = "picture.png", MimeType = "image/png", Buffer = TestImageFactory.Solid(TestImageFactory.Red, 64, 64) });
        await Expect(panel.Locator($"img[src^='{server.AppServer.ApiAppAddress}']").First).ToHaveJSPropertyAsync("naturalWidth", 64);

        await messageBox.FillAsync("Hello");
        await messageBox.PressAsync("Enter");
        await Expect(panel.GetByText("Hi, how can I help?")).ToBeVisibleAsync();

        var synthesized = await page.RunAndWaitForResponseAsync(
            () => panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelReadAloud, Exact = true }).Last.ClickAsync(),
            response => response.Url.Contains("api/v1/Chatbot/SynthesizeSpeech"));
        Assert.AreEqual((int)HttpStatusCode.OK, synthesized.Status);
        await Expect(panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelStopReading, Exact = true })).ToBeVisibleAsync();

        await panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelDictate, Exact = true }).ClickAsync();
        var stopDictation = panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelStopDictation, Exact = true });
        await Expect(stopDictation).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync((float)(toneLength + TimeSpan.FromSeconds(1)).TotalMilliseconds);
        await stopDictation.ClickAsync();
        await Expect(messageBox).ToHaveValueAsync(Heard);

        // The call reaches the api only once the microphone is open
        var called = await page.RunAndWaitForResponseAsync(
            () => panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatPanelStartVoiceCall, Exact = true }).ClickAsync(),
            response => response.Url.Contains("api/v1/Chatbot/StartVoiceCall"));
        Assert.AreEqual((int)HttpStatusCode.OK, called.Status);
        Assert.HasCount(1, realtime.Calls);

        var violations = await page.EvaluateAsync<string[]>("window.__cspViolations");
        Assert.IsEmpty(violations, string.Join(Environment.NewLine, violations));

        lock (consoleErrors)
        {
            Assert.IsEmpty(consoleErrors.Where(error => error.Contains("TypeLoadException")), string.Join(Environment.NewLine, consoleErrors));
        }
    }

    /// <summary>
    /// A hub connection that opens and never answers, as Firefox's sometimes does when it sends the socket over a connection
    /// that can't carry it: the chat's shape shows while it waits, then a Try again that opens the chat.
    /// </summary>
    [TestMethod]
    public async Task AHubConnectionThatNeverAnswers_Should_ShowAPlaceholder_ThenATryAgainThatOpensTheChat()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new LandingTestServer(environmentName: Environments.Production);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly))
                    .Start(cancellationToken);

        await server.AppServer.ConfigureBrowserApp(Page.Context);

        var reachesTheApi = new StrongBox<bool>(false);
        await Page.RouteWebSocketAsync(new Regex("/app-hub"), socket =>
        {
            // Left alone, the socket opens and its handshake gets no answer
            if (Volatile.Read(ref reachesTheApi.Value))
            {
                socket.ConnectToServer();
            }
        });

        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.Features).ToString());
        await Page.WaitForBlazorInteractive();
        await Page.Locator(".open-panel-button").ClickAsync();

        var panel = Page.Locator(".panel-cnt");
        await Expect(panel.Locator(".chat-starting")).ToBeVisibleAsync(new() { Timeout = 30_000 });

        var tryAgain = panel.GetByRole(AriaRole.Button, new() { Name = LandingStrings.AiChatRetry, Exact = true });
        await Expect(tryAgain).ToBeVisibleAsync(new() { Timeout = 60_000 });
        await Expect(panel.Locator(".chat-starting")).ToHaveCountAsync(0);

        Volatile.Write(ref reachesTheApi.Value, true);
        await tryAgain.ClickAsync();

        await Expect(panel.Locator("textarea").First).ToBeVisibleAsync(new() { Timeout = 30_000 });
    }

    /// <summary>Stands in for the text-to-speech provider with a recording a browser can play.</summary>
    private sealed class WavTextToSpeechClient(byte[] wav) : ITextToSpeechClient
    {
        public Task<TextToSpeechResponse> GetAudioAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new TextToSpeechResponse([new DataContent(wav, "audio/wav")]));

        public IAsyncEnumerable<TextToSpeechResponseUpdate> GetStreamingAudioAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("The endpoint does not stream.");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
#pragma warning restore MEAI001
