//+:cnd:noEmit
//#if (signalR == true)
using Microsoft.Extensions.AI;
using System.Collections.Concurrent;

#pragma warning disable MEAI001 // ISpeechToTextClient is still experimental.

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>
/// Stands in for the speech-to-text provider behind the chat panel's dictation (See <c>ChatbotController.TranscribeSpeech</c>):
/// it hears <see cref="Text"/> whatever it is sent, and keeps the recordings it received. Pass <see cref="ReplaceIn"/> to
/// <see cref="AppTestServer.Build"/>'s <c>configureTestServices</c>.
/// </summary>
public sealed class FakeSpeechToTextClient : ISpeechToTextClient
{
    private readonly ConcurrentQueue<byte[]> received = [];

    /// <summary>What every recording is transcribed as.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Every recording received so far, oldest first, byte for byte.</summary>
    public IReadOnlyCollection<byte[]> Received => received;

    public void ReplaceIn(IServiceCollection services)
    {
        services.RemoveAll<ISpeechToTextClient>();
        services.AddSingleton<ISpeechToTextClient>(this);
    }

    public async Task<SpeechToTextResponse> GetTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default)
    {
        using MemoryStream recording = new();
        await audioSpeechStream.CopyToAsync(recording, cancellationToken);
        received.Enqueue(recording.ToArray());

        return new SpeechToTextResponse(Text);
    }

    public IAsyncEnumerable<SpeechToTextResponseUpdate> GetStreamingTextAsync(Stream audioSpeechStream, SpeechToTextOptions? options = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("The app does not stream transcriptions.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
#pragma warning restore MEAI001
//#endif
