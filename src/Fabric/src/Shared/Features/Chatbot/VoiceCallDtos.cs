// [mirror] the api's AI chat DTOs - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/Api/AiChatDtos.cs
namespace Bit.Fabric.Shared.Features.Chatbot;

/// <summary>See <c>ChatbotController.StartVoiceCall</c>.</summary>
public class StartVoiceCallRequestDto
{
    /// <summary>The browser's WebRTC offer.</summary>
    [Required(AllowEmptyStrings = false), StringLength(maximumLength: 64 * 1024)]
    public string Sdp { get; set; } = default!;

    public int? CultureId { get; set; }

    [StringLength(maximumLength: 64)]
    public string? TimeZoneId { get; set; }

    [StringLength(maximumLength: 64)]
    public string? DeviceInfo { get; set; }

    /// <summary>See <see cref="AiChatProtocol.SupportRequestCodes"/>.</summary>
    [StringLength(maximumLength: 64)]
    public string? SupportRequestCodes { get; set; }

    /// <summary>The conversation so far, trusted and trimmed as the text chat's is (See <c>AppChatbot.BelievableHistory</c>).</summary>
    public List<AiChatMessage> ChatMessagesHistory { get; set; } = [];

    /// <summary>The caller's connection to AppHub, where the call shows what its tools show. Read for a visitor, who has no session that names it.</summary>
    [StringLength(maximumLength: 64)]
    public string? SignalRConnectionId { get; set; }

    /// <inheritdoc cref="AiChatProtocol.OnSite"/>
    public bool OnSite { get; set; }
}

public class StartVoiceCallResponseDto
{
    /// <summary>The provider's WebRTC answer.</summary>
    public string Sdp { get; set; } = default!;

    /// <summary>The server hangs up once the call reaches this.</summary>
    public TimeSpan MaxDuration { get; set; }
}
