using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Bit.Fabric.Server.Api.Infrastructure.RequestPipeline;

public static class RateLimitOptionsExtensions
{
    /// <summary>
    /// Applied with <c>[EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]</c> to the endpoints that
    /// verify a secret, send a message to a stranger or store a picture.
    /// </summary>
    public const string IDENTITY = "identity";

    public const string PUSH_NOTIFICATION = "pushNotification";

    /// <summary>
    /// Applied with <c>[EnableRateLimiting(RateLimitOptionsExtensions.SPEECH)]</c> to the endpoints of the AI chat panel
    /// that speak and listen: transcribing a recording, synthesising an answer and starting a voice call. These spend
    /// money at a third party on nothing more than a button press, so the window is far tighter than <see cref="IDENTITY"/>'s.
    /// It partitions per signed-in user, so a shared nat doesn't throttle a whole office as one caller, and per address
    /// for a visitor, whom the feature switches may let in too.
    /// </summary>
    public const string SPEECH = "speech";

    /// <summary>
    /// Applied to <c>AttachmentController.UploadAiChatImage</c>, which a visitor may call too: ten messages' pictures a
    /// minute, while a script would fill the storage until the retention job empties it.
    /// </summary>
    public const string AI_CHAT_IMAGE = "aiChatImage";

    /// <summary>
    /// Applied to <c>LicenseController.Trial</c>, which <c>bit new</c> calls once per new project without an account. Enough
    /// for a classroom or an office behind one address; it stops a script from filling the trials table.
    /// </summary>
    public const string LICENSE_TRIAL = "licenseTrial";

    /// <summary>
    /// Applied to <c>LicenseController.Claim</c>, which a waiting bit CLI calls every few seconds for up to ten minutes.
    /// </summary>
    public const string LICENSE_CLAIM = "licenseClaim";

    /// <summary>
    /// Applied to <c>ChatbotController.RequestHumanFollowUp</c>, which anyone can call and which sends the team an email: a
    /// person asks for a human a few times at most, a script would fill the team's inbox.
    /// </summary>
    public const string HUMAN_FOLLOW_UP = "humanFollowUp";

    /// <summary>
    /// Applied to <c>MonitoringsController.ProbeAddress</c> and <c>StartConnect</c>, which call whatever address a person
    /// types: more than anyone adds by hand in a minute.
    /// </summary>
    public const string APP_ADDRESS = "appAddress";

    extension(RateLimiterOptions options)
    {
        /// <summary>
        /// Registers every rate limit policy this app defines, the global limiter that backs them and the rejection
        /// status code they all answer with.
        /// </summary>
        public void AddAppRateLimitPolicies()
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(IDENTITY, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    // What anyone may call is counted by address, signed in or not: accounts are free to make.
                    partitionKey: context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null ? GetPartitionKey(context) : GetAddressKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(PUSH_NOTIFICATION, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(SPEECH, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(AI_CHAT_IMAGE, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(LICENSE_TRIAL, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(HUMAN_FOLLOW_UP, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(APP_ADDRESS, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.AddPolicy(LICENSE_CLAIM, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            // An endpoint is matched to a single policy, so the per-ip limit that holds alongside the per-user window
            // above goes on the global limiter instead, keyed off that same policy name - every other request passes
            // straight through, and the attribute stays the one place that says an endpoint is throttled. It is an
            // order of magnitude looser on purpose: an office behind one nat is a single address, so it must only
            // bite at volume no room of people could produce. What it catches is a hundred accounts driven from one
            // host, which a per-user limit is blind to.
            //
            // Both counters live in this process, so on more than one instance each limit is per instance. Neither
            // bounds the total bill either - that is a spend limit on the speech api keys, outside this app.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                IsSpeechEndpoint(context) is false
                    ? RateLimitPartition.GetNoLimiter(string.Empty)
                    : RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: GetAddressKey(context),
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 100,
                            Window = TimeSpan.FromMinutes(1)
                        }));

            static bool IsSpeechEndpoint(HttpContext context)
                => context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName is SPEECH;
        }
    }

    /// <summary>
    /// A signed-in caller is counted as that user, so neither a shared nat nor a changing ip decides what they are
    /// allowed. Anyone else is counted as the address the request arrived from, which is all a stranger really is.
    /// </summary>
    public static string GetPartitionKey(HttpContext context)
        => context.User.IsAuthenticated()
            ? $"user:{context.User.GetUserId()}"
            : GetAddressKey(context);

    /// <summary>An IPv4 address, or an IPv6 address's /64, which one home or server holds whole and could otherwise spread its calls across.</summary>
    public static string GetAddressKey(HttpContext context)
        => context.Connection.RemoteIpAddress is { AddressFamily: System.Net.Sockets.AddressFamily.InterNetworkV6, IsIPv4MappedToIPv6: false } ip
            ? $"ip6:{Convert.ToHexString(ip.GetAddressBytes(), 0, 8)}"
            : $"ip:{context.Connection.RemoteIpAddress}";
}
