// [mirror] the api's AI chat DTOs - keep in sync with:
// - src/Shared/Features/Chatbot/VoiceCallDtos.cs
// - src/Shared/Features/Chatbot/SpeechDtos.cs
// - src/Shared/Features/Chatbot/AiChatMessage.cs
namespace Bit.Fabric.LandingPage.Client.Infrastructure.Api;

/// <summary>See the api's <c>ChatbotController.StartVoiceCall</c>.</summary>
public class StartVoiceCallRequestDto
{
    /// <summary>The browser's WebRTC offer.</summary>
    public string Sdp { get; set; } = default!;

    public int? CultureId { get; set; }

    public string? TimeZoneId { get; set; }

    public string? DeviceInfo { get; set; }

    /// <summary>The conversation so far, which the server trusts no more than the text chat's.</summary>
    public List<AiChatMessage> ChatMessagesHistory { get; set; } = [];

    /// <summary>The visitor's connection to AppHub, where the call shows what its tools show.</summary>
    public string? SignalRConnectionId { get; set; }

    /// <summary>The call is made on the site, which has none of what the app's own tools need.</summary>
    public bool OnSite { get; set; }
}

public class StartVoiceCallResponseDto
{
    /// <summary>The provider's WebRTC answer.</summary>
    public string Sdp { get; set; } = default!;

    /// <summary>The server hangs up once the call reaches this.</summary>
    public TimeSpan MaxDuration { get; set; }
}

public enum AiChatMessageRole
{
    User,
    Assistant
}

/// <summary>One message of the conversation a voice call carries on.</summary>
public class AiChatMessage
{
    public AiChatMessageRole Role { get; set; }

    public string? Content { get; set; }

    /// <summary>The server's signature over <see cref="Content"/>; null on anything the assistant didn't write.</summary>
    public string? Signature { get; set; }
}

public class TranscribeSpeechResponseDto
{
    public string Text { get; set; } = string.Empty;
}

public class SynthesizeSpeechRequestDto
{
    public string Text { get; set; } = default!;

    /// <summary>What the server signed <see cref="Text"/> with when it wrote it.</summary>
    public string Signature { get; set; } = default!;
}
