using Microsoft.AspNetCore.SignalR;

namespace Boilerplate.Server.Web.Infrastructure.Services;

/// <summary>
/// Over long polling, which SignalR falls back to where a network lets no WebSocket through, the request that opened the
/// connection is over by the time the circuit starts, and the circuit's services read it from <see cref="IHttpContextAccessor"/>
/// (See Program.Services.cs).
/// </summary>
public class CircuitHttpContextFilter(IHttpContextAccessor httpContextAccessor) : IHubFilter
{
    public ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        httpContextAccessor.HttpContext ??= invocationContext.Context.GetHttpContext();

        return next(invocationContext);
    }
}
