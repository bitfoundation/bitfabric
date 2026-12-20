using System.Threading.RateLimiting;

namespace Boilerplate.LandingPage.Server.Infrastructure;

public static class LandingRateLimits
{
    public const string Waitlist = "waitlist";

    public const string Chat = "chat";

    /// <summary>
    /// What one address may send the waitlist in ten minutes: through its endpoints, and on Blazor Server, where the form
    /// calls the service itself (See DirectWaitlistClient).
    /// </summary>
    public static SlidingWindowRateLimiterOptions WaitlistAllowance => new()
    {
        PermitLimit = 5,
        Window = TimeSpan.FromMinutes(10),
        SegmentsPerWindow = 5,
        QueueLimit = 0
    };
}
