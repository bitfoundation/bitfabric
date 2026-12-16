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

    /// <summary>Read from the request rather than the session: a failed sign-in has none, and a new one has no device yet.</summary>
    public string? Device => HttpContext?.Request.GetDeviceInfo();
}
