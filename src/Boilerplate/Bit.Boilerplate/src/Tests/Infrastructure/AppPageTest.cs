//+:cnd:noEmit
using Microsoft.Playwright.TestAdapter;

namespace Boilerplate.Tests.Infrastructure;

public class AppPageTest : PageTest
{
    /// <summary>
    /// How long anything in this suite waits before giving up. Set on the context rather than the page so that pages
    /// this test opens later - the external sign-in popup, for one - are as patient as the first one.
    /// </summary>
    private static readonly TimeSpan defaultTimeout = TimeSpan.FromMinutes(1);

    [TestInitialize]
    public async Task PageTimeoutSetup()
    {
        Context.SetDefaultTimeout((float)defaultTimeout.TotalMilliseconds);
        Assertions.SetDefaultExpectTimeout((float)defaultTimeout.TotalMilliseconds);

        if (AnswersConsentBanner)
        {
            await AnswerConsentBanner(Context);
        }

        if (ClosesStatusNotices)
        {
            await CloseStatusNotices(Context);
        }
    }

    /// <summary>
    /// Whether the status page's notice is closed whenever it is in the way (See <see cref="CloseStatusNotices(IBrowserContext)"/>).
    /// Off only where the notice itself is wanted (See <see cref="FakeStatusPage"/>).
    /// </summary>
    protected virtual bool ClosesStatusNotices => true;

    /// <summary>
    /// Closes the status page's notice (See <c>StatusPageNotice</c>) on every page of <paramref name="context"/> whenever it
    /// is in the way of an action. While the app's status page has an open incident, the notice sits over the bottom-end
    /// corner of every page, along the bottom on a phone, and like the consent banner it takes the clicks meant for
    /// whatever is under it: the Sign out button, the chat's Send, the image editor's Save. The incident is the status
    /// page's, not the test's; the notice's own behaviour is the StatusPage tests'.
    /// </summary>
    protected static async Task CloseStatusNotices(IBrowserContext context)
    {
        // A page the test opens later, the external sign-in popup for one, gets it as it opens. Only a page that closed
        // before its handler was added fails here, and it has no notice left to close.
        context.Page += async (_, page) =>
        {
            try
            {
                await CloseStatusNotices(page);
            }
            catch (PlaywrightException) when (page.IsClosed) { }
        };

        foreach (var page in context.Pages)
        {
            await CloseStatusNotices(page);
        }
    }

    /// <inheritdoc cref="CloseStatusNotices(IBrowserContext)"/>
    public static Task CloseStatusNotices(IPage page) =>
        page.AddLocatorHandlerAsync(page.Locator(".status-notice"), async notice =>
        {
            // On a phone the notice is a bottom sheet, which the on-screen keyboard covers while a field has focus.
            await page.EvaluateAsync("() => document.activeElement?.blur()");
            await notice.Locator(".close").ClickAsync();
        });

    /// <summary>
    /// Whether the banner is answered ahead of the app for this test. Off only where the banner itself is wanted.
    /// </summary>
    protected virtual bool AnswersConsentBanner => true;

    /// <summary>
    /// Answers the consent banner before the app gets to ask. It is a modeless panel over the bottom of the page, so
    /// for as long as it is unanswered it takes the clicks meant for whatever is under it - the sign in button on a
    /// short page, the chat launcher - and every test that goes near one fails on an element that is plainly visible.
    /// <para>
    /// Refused rather than granted: a test has no use for anything the banner asks about, and granting would let the
    /// ad script load from the actual ad network.
    /// </para>
    /// </summary>
    private static async Task AnswerConsentBanner(IBrowserContext context)
    {
        var refusals = string.Join(';', ConsentService.AskableCategories.Select(category => $"{category}=0"));

        await context.AddInitScriptAsync($"localStorage.setItem('{ConsentService.StorageKey}', '{refusals}');");
    }

    /// <summary>
    /// <see cref="NewBrowserContext(Uri)"/> pointed at <paramref name="server"/>'s api, with its
    /// <see cref="AppTestServer.BrowserAppConfiguration"/>, as <see cref="AppTestServer.Start"/> points the first browser.
    /// </summary>
    protected async Task<IBrowserContext> NewBrowserContext(AppTestServer server)
    {
        var context = await NewBrowserContext(Browser);

        await server.ConfigureBrowserApp(context);

        return context;
    }

    /// <summary>
    /// Opens a second browser - an isolated context, i.e. its own storage and its own session - already carrying this
    /// suite's timeout and pointed at <paramref name="serverAddress"/>. The caller owns the context and disposes it.
    /// <para>
    /// Both of those are easy to forget and neither fails loudly: a context left on Playwright's own 30 second default
    /// simply gives up sooner than the first browser on the very same step, and one that never had the server address
    /// injected talks to whatever the app was built against.
    /// </para>
    /// </summary>
    protected async Task<IBrowserContext> NewBrowserContext(Uri serverAddress)
    {
        var context = await NewBrowserContext(Browser);

        await SetBlazorWebAssemblyServerAddress(serverAddress, context);

        return context;
    }

    /// <summary>
    /// A context on <paramref name="browser"/> set up like this test's own - the suite's timeout, the consent banner
    /// answered - for a test that has to launch a browser of its own. Playwright launches one per worker and every
    /// class landing there shares it, so a <see cref="LaunchOptionsAsync"/> override only counts for the first.
    /// </summary>
    protected async Task<IBrowserContext> NewBrowserContext(IBrowser browser)
    {
        var context = await browser.NewContextAsync(ContextOptions());

        context.SetDefaultTimeout((float)defaultTimeout.TotalMilliseconds);

        await AnswerConsentBanner(context);

        if (ClosesStatusNotices)
        {
            await CloseStatusNotices(context);
        }

        return context;
    }

    /// <summary>
    /// Passes the server address to the Blazor WebAssembly app through a <c>startupParams</c> JS function that
    /// Client.Web/Program.cs reads on startup, overriding the app's configured ServerAddress so the browser app talks to
    /// our test server rather than a hard-coded address.
    /// More info: https://stackoverflow.com/questions/60831359/how-are-string-args-passed-to-program-main-in-a-blazor-webassembly-app
    /// </summary>
    protected async Task SetBlazorWebAssemblyServerAddress(Uri serverAddress, IBrowserContext context)
    {
        await context.AddInitScriptAsync($"window.startupParams = function() {{ return [ 'ServerAddress={serverAddress}' ]; }};");
    }

    //#if (signalR == true)
    /// <summary>
    /// A context pointed at <paramref name="server"/>, on a chromium of its own whose microphone plays a tone of
    /// <paramref name="soundLength"/> once, then silence, with the page allowed to open it - for the chat panel's dictation,
    /// with a <see cref="FakeSpeechToTextClient"/> deciding what the tone is heard as. The browser closes with the context.
    /// <para>
    /// Its own browser, because the worker's shared one runs the headless shell, which has no audio stack, and is launched
    /// without these switches. Chromium only: firefox can fake a device but not what it hears, webkit neither, so on any
    /// other <c>BROWSER</c> the test is inconclusive.
    /// </para>
    /// </summary>
    protected async Task<IBrowserContext> NewBrowserContextWithMicrophone(AppTestServer server, TimeSpan soundLength)
    {
        if (PlaywrightSettingsProvider.BrowserName is not Microsoft.Playwright.BrowserType.Chromium)
            Assert.Inconclusive($"Only chromium can play a file into the microphone; this run is on {PlaywrightSettingsProvider.BrowserName}.");

        var options = (await LaunchOptionsAsync())!;

        options.Channel = "chromium";
        options.Args =
        [
            .. options.Args ?? [],
            "--use-fake-ui-for-media-stream",
            "--use-fake-device-for-media-stream",
            // %noloop: chromium otherwise plays the file for as long as the microphone is open.
            $"--use-file-for-fake-audio-capture={WriteToneWavFile(soundLength)}%noloop",
        ];

        var browser = await BrowserType.LaunchAsync(options);

        var context = await NewBrowserContext(browser);
        context.Close += (_, _) => _ = browser.CloseAsync();

        // getUserMedia asks the page's own permission before the switches above get a say.
        await context.GrantPermissionsAsync(["microphone"]);

        await server.ConfigureBrowserApp(context);

        return context;
    }

    /// <summary>A 16 kHz, 16-bit, mono wav of a 440 Hz tone, the format chromium's fake microphone plays.</summary>
    private static string WriteToneWavFile(TimeSpan length)
    {
        const int sampleRate = 16_000;

        var samples = (int)(sampleRate * length.TotalSeconds);
        var wavFile = Path.Combine(Path.GetTempPath(), $"boilerplate-tests-tone-{samples}.wav");

        if (File.Exists(wavFile))
            return wavFile;

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + samples * 2);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(samples * 2);

            for (var i = 0; i < samples; i++)
            {
                writer.Write((short)(short.MaxValue / 4 * Math.Sin(2 * Math.PI * 440 * i / sampleRate)));
            }
        }

        // Written whole and moved into place, so a test running in parallel never plays half a file.
        var partialFile = $"{wavFile}.{Guid.NewGuid():N}";
        File.WriteAllBytes(partialFile, stream.ToArray());
        File.Move(partialFile, wavFile, overwrite: true);

        return wavFile;
    }
    //#endif

    /// <summary>
    /// Runs the selected <c>BROWSER</c> on another computer when <c>PLAYWRIGHT_SERVER_ENDPOINT</c> (see .runsettings)
    /// points at a Playwright server there - most usefully a mac, where webkit runs against the actual Apple frameworks
    /// and is as close to Safari as automation gets, but chromium and firefox connect the same way.
    /// </summary>
    public override async Task<(string, BrowserTypeConnectOptions?)?> ConnectOptionsAsync()
    {
        if (Environment.GetEnvironmentVariable("PLAYWRIGHT_SERVER_ENDPOINT") is { Length: > 0 } playwrightServerEndpoint)
            return (playwrightServerEndpoint, new());

        return await base.ConnectOptionsAsync();
    }

    /// <summary>
    /// Runs the headless tests on <c>chromium-headless-shell</c> - the small headless-only build that plain
    /// <c>Headless = true</c> used to mean before Playwright 1.49 made the <c>chromium</c> channel launch the real Chrome
    /// browser in its new headless mode. The shell is what the suite actually needs and is markedly cheaper.
    /// </summary>
    public override async Task<BrowserTypeLaunchOptions?> LaunchOptionsAsync()
    {
        var options = new BrowserTypeLaunchOptions(PlaywrightSettingsProvider.LaunchOptions);

        // The shell has no UI at all, so a debugging run must keep the full browser. .runsettings documents both switches.
        var isHeadedRun = options.Headless is false
            || Environment.GetEnvironmentVariable("HEADED") is "1"
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PWDEBUG")) is false;

        // The channel names a chromium build, so it must not be handed to a firefox / webkit run (See .runsettings' BROWSER).
        // Qualified because the inherited BrowserType property (an IBrowserType) shadows the type of the same name.
        if (isHeadedRun is false && PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Chromium)
        {
            options.Channel = "chromium-headless-shell";
        }

        if (PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Firefox)
        {
            // An automated firefox neither grants nor refuses a notification permission: no doorhanger is ever shown
            // and Notification.requestPermission() simply stays pending, which hangs whatever awaited it. 2 is deny,
            // so the answer comes back right away - the same "denied" chromium reports here without being told to.
            options.FirefoxUserPrefs = new Dictionary<string, object> { ["permissions.default.desktop-notification"] = 2 };
        }

        return options;
    }

    /// <summary>
    /// Video recording costs CPU on every test, which is exactly what makes tests flaky on constrained CI runners.
    /// <c>TestRunCount</c> is 1 on the first attempt and increments per retry, so the first attempt runs without a video
    /// and only the retries of an already failing test are recorded - a failure still ends up with a video to look at.
    /// </summary>
    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.IgnoreHTTPSErrors = true;

        return TestContext.TestRunCount > 1 ? options.EnableVideoRecording(TestContext) : options;
    }

    /// <summary>
    /// No context means the browser never came up - a Playwright server that refused the client, for one - and a
    /// NullReferenceException here would only be reported next to that error, as if it were a second one.
    /// </summary>
    [TestCleanup]
    public virtual async ValueTask Cleanup()
    {
        if (Context is not null)
        {
            await Context.FinalizeVideoRecording(TestContext);
        }
    }
}
