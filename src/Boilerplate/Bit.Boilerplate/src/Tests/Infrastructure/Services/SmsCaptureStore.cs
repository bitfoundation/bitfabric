using System.Collections.Concurrent;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>A text message <see cref="TestPhoneService"/> captured, to the number in E.164 as the app normalized it.</summary>
public sealed record CapturedSms(string PhoneNumber, string MessageText);

/// <summary>
/// A per-<see cref="AppTestServer"/> singleton that holds every text message <see cref="TestPhoneService"/> captured, the
/// counterpart of <see cref="EmailCaptureStore"/> for the codes the app texts (See <see cref="AppTestServer.WaitForCapturedSms"/>).
/// </summary>
public sealed class SmsCaptureStore
{
    private readonly ConcurrentQueue<CapturedSms> captured = [];

    /// <summary>Every text message captured so far, oldest first.</summary>
    public IReadOnlyCollection<CapturedSms> Captured => captured;

    public void Add(CapturedSms sms) => captured.Enqueue(sms);
}
