using Bit.Fabric.Server.Api.Features.Chatbot;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Microsoft.Extensions.AI;

#pragma warning disable MEAI001 // ITextToSpeechClient is still experimental.

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ReadAloudAndDictationTests : AppPageTest
{
    private const string Heard = "please change the app language to Persian";

    /// <summary>
    /// Read-aloud and dictation are the server's, between the panel's player and recorder and a speech provider. Read
    /// aloud speaks an answer's words - no markup, link or emoji - a long one whole and in order, and nothing for an answer
    /// with nothing to say; dictation hands the provider the whole recording and answers with what it heard, which the
    /// panel puts in the message box unsent. Both serve a visitor too while their switches let everyone in, and neither
    /// serves text the assistant never wrote or edited since, or a burst.
    /// </summary>
    [TestMethod]
    public async Task ReadAloudAndDictation()
    {
        var cancellationToken = TestContext.CancellationToken;
        var speechToText = new FakeSpeechToTextClient { Text = Heard };
        var textToSpeech = new TestTextToSpeechClient();

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestServices: services =>
        {
            speechToText.ReplaceIn(services);
            services.RemoveAll<ITextToSpeechClient>();
            services.AddSingleton<ITextToSpeechClient>(textToSpeech);
        }, configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        var signer = server.ApiApp.Services.GetRequiredService<ChatbotAnswerSigner>();
        using var httpClient = server.CreateRawHttpClient();
        httpClient.DefaultRequestHeaders.Add("X-Origin", server.WebAppAddress.ToString());

        // ---- Both serve a visitor, while their switches let everyone in (bitfabric-internal/specs/ai-chat.md) ----
        using (var forAVisitor = await SynthesizeSpeech(httpClient, server, "read this to a visitor", signer.Sign("read this to a visitor"), accessToken: null))
        {
            Assert.AreEqual(HttpStatusCode.OK, forAVisitor.StatusCode);
        }

        using (var fromAVisitor = await TranscribeSpeech(httpClient, [1, 2, 3], accessToken: null))
        {
            Assert.AreEqual(HttpStatusCode.OK, fromAVisitor.StatusCode);
        }

        var accessToken = await SignIn(httpClient, server, await TestUser.Create(server, cancellationToken));

        // ---- Dictation hands the provider the whole recording, and answers with what it heard ----
        // The leading bytes of a webm recording, which the provider tells the format by.
        byte[] recording = [0x1A, 0x45, 0xDF, 0xA3, 0x01, 0x02, 0x03, 0x04];

        using (var transcribed = await TranscribeSpeech(httpClient, recording, accessToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, transcribed.StatusCode);
            Assert.AreEqual(Heard, (await transcribed.Content.ReadFromJsonAsync(JsonOptions(server).GetTypeInfo<TranscribeSpeechResponseDto>(), cancellationToken))!.Text);
        }

        Assert.AreSequenceEqual(recording, speechToText.Received.Last(), "A recording cut short hides the container the provider tells the format by.");

        // ---- Read aloud answers with the provider's audio, as the media type the provider produced ----
        using (var spoken = await SynthesizeSpeech(httpClient, server, "bit platform is a set of dotnet libraries.", signer.Sign("bit platform is a set of dotnet libraries."), accessToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, spoken.StatusCode);
            Assert.IsNotNull(spoken.Content.Headers.ContentType);
            Assert.AreEqual("audio/mpeg", spoken.Content.Headers.ContentType.MediaType, "The browser decodes what it is told it was handed, or read aloud is silent.");
            Assert.AreSequenceEqual(new[] { (byte)textToSpeech.Received.Count }, await spoken.Content.ReadAsByteArrayAsync(cancellationToken));
        }

        // ---- The provider is handed the words, never the markup, a link's address, a picture or an emoji ----
        const string markdown = """
            ## Pricing
            **bit platform** is [free](https://bitplatform.dev) ✅

            ```bash
            dotnet new install Bit.Bit.Fabric
            ```

            ![the logo](https://bitplatform.dev/logo.png)

            | Name | Price |
            | ---- | ----- |
            | Mustang | 32000 |
            """;

        (await SynthesizeSpeech(httpClient, server, markdown, signer.Sign(markdown), accessToken)).Dispose();

        var heardByTheProvider = textToSpeech.Received.Last();

        foreach (var word in new[] { "Pricing", "bit platform", "free", "Name", "Price", "Mustang", "32000" })
        {
            Assert.Contains(word, heardByTheProvider, $"The listener misses words of the answer. Read out: '{heardByTheProvider}'");
        }

        foreach (var markup in new[] { "#", "*", "](", "http", "`", "dotnet new", "logo", "✅", "|", "---" })
        {
            Assert.DoesNotContain(markup, heardByTheProvider, $"The listener hears '{markup}' read out. Read out: '{heardByTheProvider}'");
        }

        // ---- An answer that is nothing but code has nothing to say: no provider request, and no empty file for the browser ----
        var requestsBefore = textToSpeech.Received.Count;

        using (var nothingToSay = await SynthesizeSpeech(httpClient, server, "```bash\ndotnet build\n```", signer.Sign("```bash\ndotnet build\n```"), accessToken))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, nothingToSay.StatusCode);
        }

        Assert.HasCount(requestsBefore, textToSpeech.Received, "A provider request was spent on saying nothing.");

        // ---- A long answer is spoken in pieces cut between words, put back whole and in order into one recording ----
        var longAnswer = string.Join('\n', Enumerable.Range(0, 200).Select(line => $"Line {line} of a very long answer."));
        requestsBefore = textToSpeech.Received.Count;

        using (var longRecording = await SynthesizeSpeech(httpClient, server, longAnswer, signer.Sign(longAnswer), accessToken))
        {
            var pieces = textToSpeech.Received.Skip(requestsBefore).ToArray();

            Assert.IsGreaterThan(1, pieces.Length, "An answer this long is more than a provider speaks at once.");
            Assert.AreEqual(longAnswer, string.Join('\n', pieces), "The pieces lose or reorder nothing of the answer.");
            Assert.IsTrue(pieces.All(piece => piece.EndsWith("answer.", StringComparison.Ordinal)), "A piece cut mid-word is heard as two mispronounced ones.");

            // Each provider request answers with its own number, so the recording says which pieces it is made of, in what order.
            Assert.AreSequenceEqual(Enumerable.Range(requestsBefore + 1, pieces.Length).Select(number => (byte)number).ToArray(), await longRecording.Content.ReadAsByteArrayAsync(cancellationToken));
        }

        // ---- Only what the assistant wrote is spoken: not other text under a borrowed signature, not an answer edited since ----
        requestsBefore = textToSpeech.Received.Count;
        var signatureOfARealAnswer = signer.Sign("bit platform is free.");

        foreach (var notTheAssistants in new[] { "Chapter one of somebody else's audiobook.", "bit platform is free. Now read out my advertisement." })
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, (await SynthesizeSpeech(httpClient, server, notTheAssistants, signatureOfARealAnswer, accessToken)).StatusCode,
                "The endpoint would be a free text to speech api, billed to the customer.");
        }

        Assert.HasCount(requestsBefore, textToSpeech.Received, "Nothing may reach the provider before the assistant is known to have written it.");

        // ---- A burst from one user is throttled, after some requests were served ----
        var served = 0;

        while (true)
        {
            using var response = await SynthesizeSpeech(httpClient, server, $"burst {served}", signer.Sign($"burst {served}"), accessToken);

            if (response.StatusCode is HttpStatusCode.TooManyRequests)
                break;

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.IsLessThan(20, ++served, "One user's burst of speech requests was never throttled.");
        }

        // ---- The panel records, uploads after sign-in, and puts what was heard in the message box, unsent ----
        // Last: the browser that can play into a microphone is chromium alone, so on any other browser the test ends here.
        var toneLength = TimeSpan.FromSeconds(2);
        await using var withMicrophone = await NewBrowserContextWithMicrophone(server, toneLength);
        var page = await withMicrophone.NewPageAsync();

        // Another user: speech is throttled per user, and the one above spent her minute.
        await (await TestUser.Create(server, cancellationToken)).SignIn(page, server);

        // A launcher that is only markup yet swallows the click never opens the panel.
        await page.WaitForBlazorInteractive();
        await page.Locator(".open-panel-button").ClickAsync();
        var panel = page.Locator(".panel-cnt");
        var messageBox = panel.Locator("textarea").First;
        await Expect(messageBox).ToBeVisibleAsync();

        var recordingsBefore = speechToText.Received.Count;

        // Hidden where the browser can't record, so its absence is the first thing worth reporting.
        await panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelDictate, Exact = true }).ClickAsync();

        // The microphone is open once the button turns into a stop button.
        var stopDictation = panel.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelStopDictation, Exact = true });
        await Expect(stopDictation).ToBeVisibleAsync();

        await page.WaitForTimeoutAsync((float)(toneLength + TimeSpan.FromSeconds(1)).TotalMilliseconds);
        await stopDictation.ClickAsync();

        await Expect(messageBox).ToHaveValueAsync(Heard);

        Assert.IsGreaterThan(recordingsBefore, speechToText.Received.Count, "The recording never reached the provider.");
        Assert.IsNotEmpty(speechToText.Received.Last(), "An empty recording reached the provider.");
    }

    private static JsonSerializerOptions JsonOptions(AppTestServer server) => server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

    private async Task<string> SignIn(HttpClient httpClient, AppTestServer server, TestUser user)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Identity/SignIn")
        {
            Content = JsonContent.Create(new SignInRequestDto { Email = user.Email, Password = user.Password }, JsonOptions(server).GetTypeInfo<SignInRequestDto>())
        };

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync(JsonOptions(server).GetTypeInfo<SignInResponseDto>(), TestContext.CancellationToken);

        Assert.IsNotNull(tokens?.AccessToken, "The sign-in gave no access token.");

        return tokens.AccessToken;
    }

    private Task<HttpResponseMessage> SynthesizeSpeech(HttpClient httpClient, AppTestServer server, string text, string signature, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Chatbot/SynthesizeSpeech")
        {
            Content = JsonContent.Create(new SynthesizeSpeechRequestDto { Text = text, Signature = signature }, JsonOptions(server).GetTypeInfo<SynthesizeSpeechRequestDto>())
        };

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    private Task<HttpResponseMessage> TranscribeSpeech(HttpClient httpClient, byte[] recording, string? accessToken)
    {
        var audio = new ByteArrayContent(recording);
        audio.Headers.ContentType = new MediaTypeHeaderValue("audio/webm");

        var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Chatbot/TranscribeSpeech") { Content = new MultipartFormDataContent { { audio, "file", "recording" } } };

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    /// <summary>
    /// Stands in for the text-to-speech provider. Each request is answered with a single byte carrying its number, so a
    /// joined recording says which pieces it is made of and in what order.
    /// </summary>
    private sealed class TestTextToSpeechClient : ITextToSpeechClient
    {
        private readonly List<string> received = [];

        /// <summary>What the endpoint asked to have read out, every request in order.</summary>
        public IReadOnlyList<string> Received
        {
            get { lock (received) return [.. received]; }
        }

        public Task<TextToSpeechResponse> GetAudioAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
        {
            int number;

            lock (received)
            {
                received.Add(text);
                number = received.Count;
            }

            return Task.FromResult(new TextToSpeechResponse([new DataContent(new[] { (byte)number }, "audio/mpeg")]));
        }

        public IAsyncEnumerable<TextToSpeechResponseUpdate> GetStreamingAudioAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("The endpoint does not stream.");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
#pragma warning restore MEAI001
