using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.AI;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>What the panel keeps, forgets and says when things don't go to their end.</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AiChatPanelStatesTests : AiChatPanelTestBase
{
    private const string Question = "How do I change my email?";

    /// <summary>
    /// A reload while the answer is still being written keeps the question. Signing out erases the conversation from the
    /// device, though the panel wasn't opened since the reload, and also when another account of the device takes over.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task TheQuestion_Should_BeKeptBeforeItsAnswer_AndErasedBySigningOut(bool anotherAccountTakesOver)
    {
        var chatClient = new TestChatClient { StreamingChunks = _ => ["Open", " the settings."], PauseAfterFirstChunk = new() };
        await using var server = await StartServer(chatClient);

        if (anotherAccountTakesOver)
        {
            await (await TestUser.Create(server, TestContext.CancellationToken)).SignIn(Page, server);
        }

        var user = await TestUser.Create(server, TestContext.CancellationToken);
        await user.SignIn(Page, server);

        var panel = await OpenChatPanel();
        await SendChatMessage(panel, Question, chatClient);
        await WaitUntilKeptOnTheDevice(Question);

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        Assert.IsTrue(await IsKeptOnTheDevice(Question));

        await SignOut();

        await WaitUntilErasedFromTheDevice();
    }

    /// <summary>Each press of a thumb counts once, by its side; taking it back counts nothing.</summary>
    [TestMethod]
    public async Task ARating_Should_BeCountedByItsSide()
    {
        var ratings = new ConcurrentQueue<object?>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name is "chatbot.rated_answers") meterListener.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) => ratings.Enqueue(tags[0].Value));
        listener.Start();

        var chatClient = new TestChatClient();
        await using var server = await StartServer(chatClient);
        await (await TestUser.Create(server, TestContext.CancellationToken)).SignIn(Page, server);

        var panel = await OpenChatPanel();
        await SendChatMessage(panel, Question, chatClient);

        var good = panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatGoodAnswer });
        var bad = panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatBadAnswer });

        await good.ClickAsync();
        await Expect(good).ToHaveAttributeAsync("aria-pressed", "true");
        await bad.ClickAsync();
        await Expect(bad).ToHaveAttributeAsync("aria-pressed", "true");
        await bad.ClickAsync();
        await Expect(bad).ToHaveAttributeAsync("aria-pressed", "false");

        Assert.AreSequenceEqual<object?>(["up", "down"], ratings);
    }

    /// <summary>The next person at an open chat starts with an empty one, which the device keeps for them as it did before.</summary>
    [TestMethod]
    public async Task AnOpenChat_Should_KeepTheNextPersonsConversation()
    {
        var chatClient = new TestChatClient();
        await using var server = await StartServer(chatClient);
        await (await TestUser.Create(server, TestContext.CancellationToken)).SignIn(Page, server);

        var panel = await OpenChatPanel();
        await SendChatMessage(panel, Question, chatClient);
        await WaitUntilKeptOnTheDevice(Question);
        await Page.Keyboard.PressAsync("Escape");

        await SignOut();
        await WaitUntilErasedFromTheDevice();

        const string nextQuestion = "Where are my devices?";
        panel = await OpenChatPanel();
        await SendChatMessage(panel, nextQuestion, chatClient);
        await WaitUntilKeptOnTheDevice(nextQuestion);
        Assert.IsFalse(await IsKeptOnTheDevice(Question));
    }

    /// <summary>In WebAssembly the chat's own files are downloaded as the panel opens.</summary>
    [TestMethod]
    public async Task APanelWhoseFilesDidNotArrive_Should_SaySo_AndOpenOnTheNextTry()
    {
        await using var server = await StartServer(new TestChatClient(), nameof(BlazorWebAppMode.BlazorWebAssembly));

        var chatFiles = new Regex(@"Bit\.BlazorUI\.AI\.[^/]*$");
        await Page.RouteAsync(chatFiles, route => route.AbortAsync());

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());
        await Page.WaitForBlazorInteractive();
        await Page.Locator(".open-panel-button").ClickAsync();

        var panel = Page.Locator(".panel-cnt");
        await Expect(panel.GetByText(AppStrings.LoadFailed)).ToBeVisibleAsync();

        await Page.UnrouteAsync(chatFiles);
        // The button loads the page anew: the runtime keeps a download that failed.
        await Page.RunAndWaitForNavigationAsync(() => panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.TryAgain }).ClickAsync());

        await OpenChatPanel();
    }

    /// <summary>Pictures need an account, and each one picked asks for it: together they ask once, and the panel comes back.</summary>
    [TestMethod]
    public async Task PicturesPickedTogether_Should_AskForOneSignIn()
    {
        await using var server = await StartServer(new TestChatClient());

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        var panel = await OpenChatPanel();

        await panel.Locator("input[type=file]").SetInputFilesAsync([Picture("first.png"), Picture("second.png")]);

        var signIn = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.SignIn, Exact = true });
        await Expect(signIn).ToBeVisibleAsync();
        await Expect(panel).ToBeHiddenAsync();

        await signIn.GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }).ClickAsync();

        await Expect(signIn).ToHaveCountAsync(0);
        await Expect(panel).ToBeVisibleAsync();

        static FilePayload Picture(string name) => new()
        {
            Name = name,
            MimeType = "image/png",
            Buffer = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==")
        };
    }

    [TestMethod]
    public async Task AnAnswerThatCannotBeReadAloud_Should_SayWhy()
    {
        var chatClient = new TestChatClient();
        await using var server = await StartServer(chatClient);
        await (await TestUser.Create(server, TestContext.CancellationToken)).SignIn(Page, server);

        var panel = await OpenChatPanel();
        await SendChatMessage(panel, Question, chatClient);

        await panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelReadAloud, Exact = true }).Last.ClickAsync();

        await Expect(Page.GetByText(AppStrings.AiChatVoiceNotSetUp)).ToBeVisibleAsync();
        await Expect(panel.GetByText(AppStrings.AiChatReadAloudFailed)).ToBeVisibleAsync();
    }

    private async Task<AppTestServer> StartServer(TestChatClient chatClient, string blazorMode = nameof(BlazorWebAppMode.BlazorServer))
    {
        var server = new AppTestServer(Context);

        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = blazorMode;
                configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";
                configuration["AI:OpenAI:TextToSpeechApiKey"] = null;
            }).Start(TestContext.CancellationToken);

        return server;
    }

    private async Task SignOut()
    {
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);
        await Page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut }).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();
    }

    private async Task WaitUntilErasedFromTheDevice()
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(20);

        while (await IsKeptOnTheDevice(Question))
        {
            Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, "The conversation is still on the device after signing out.");

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.CancellationToken);
        }
    }
}
