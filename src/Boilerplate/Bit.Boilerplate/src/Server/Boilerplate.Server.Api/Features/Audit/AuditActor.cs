//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Audit;

/// <summary>
/// Who is acting in the current request, and from where, for the rows the activity log writes. A singleton, like
/// TenantProvider, so the pooled <see cref="AppDbContext"/> reads it; without a request, such as in a background job, it is
/// the app itself (System).
/// </summary>
public partial class AuditActor(IHttpContextAccessor httpContextAccessor)
{
    private HttpContext? HttpContext => httpContextAccessor.HttpContext;

    public Guid? UserId => HttpContext?.User is { } user && user.IsAuthenticated() ? user.GetUserId() : null;

    /// <summary>A request with nobody signed in, such as a sign-up or a password reset, rather than the app's own work.</summary>
    public bool IsAnonymousRequest => HttpContext is not null && UserId is null;

    //#if (multitenant == true)
    public Guid? TenantId => HttpContext?.User is { } user && user.IsAuthenticated() ? user.GetTenantId() : null;
    //#endif

    public string? Ip => HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? Device => HttpContext?.Request is { } request ? DescribeDevice(request) : null;

    /// <summary>
    /// "Chrome on Windows" from the browser's User-Agent, or "Android app" from the platform an app on a device sends in
    /// X-App-Platform. Read from the request rather than the session: a failed sign-in has none, and a new one has no device yet.
    /// </summary>
    public static string? DescribeDevice(HttpRequest request)
    {
        if (Enum.TryParse<AppPlatformType>(request.Headers["X-App-Platform"].FirstOrDefault(), ignoreCase: true, out var platform)
            && platform is not AppPlatformType.Web)
            return $"{platform switch { AppPlatformType.Ios => "iOS", AppPlatformType.MacOS => "macOS", _ => platform.ToString() }} app";

        var userAgent = request.Headers.UserAgent.ToString();

        if (string.IsNullOrWhiteSpace(userAgent))
            return null;

        string? browser = userAgent switch
        {
            _ when userAgent.Contains("Edg/", StringComparison.Ordinal) => "Edge",
            _ when userAgent.Contains("OPR/", StringComparison.Ordinal) => "Opera",
            _ when userAgent.Contains("Firefox/", StringComparison.Ordinal) || userAgent.Contains("FxiOS/", StringComparison.Ordinal) => "Firefox",
            _ when userAgent.Contains("Chrome/", StringComparison.Ordinal) || userAgent.Contains("CriOS/", StringComparison.Ordinal) => "Chrome",
            _ when userAgent.Contains("Safari/", StringComparison.Ordinal) => "Safari",
            _ => null
        };

        string? system = userAgent switch
        {
            _ when userAgent.Contains("iPhone", StringComparison.Ordinal) => "iPhone",
            _ when userAgent.Contains("iPad", StringComparison.Ordinal) => "iPad",
            _ when userAgent.Contains("Android", StringComparison.Ordinal) => "Android",
            _ when userAgent.Contains("Windows", StringComparison.Ordinal) => "Windows",
            _ when userAgent.Contains("CrOS", StringComparison.Ordinal) => "ChromeOS",
            _ when userAgent.Contains("Mac OS X", StringComparison.Ordinal) => "macOS",
            _ when userAgent.Contains("Linux", StringComparison.Ordinal) => "Linux",
            _ => null
        };

        return (browser, system) switch
        {
            (not null, not null) => $"{browser} on {system}",
            (not null, null) => browser,
            (null, not null) => system,
            _ => userAgent.Length > 128 ? userAgent[..128] : userAgent
        };
    }
}
