namespace Bit.Fabric.LandingPage.Server.Infrastructure.Services;

/// <summary>The landing server's <see cref="IPageCompleteness"/>: marks the request, whose answer LandingResponseCachePolicy then doesn't keep.</summary>
public class ServerPageCompleteness(IHttpContextAccessor httpContextAccessor) : IPageCompleteness
{
    public void MarkIncomplete() => httpContextAccessor.HttpContext?.MarkIncomplete();
}
