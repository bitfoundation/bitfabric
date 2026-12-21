using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>The services of the view whose work runs now, for a service the app resolves in a scope of its own.</summary>
public sealed class WorkbenchCircuitServices
{
    private static readonly AsyncLocal<IServiceProvider?> current = new();

    public IServiceProvider? Services
    {
        get => current.Value;
        set => current.Value = value;
    }
}

/// <summary>Hands each piece of a view's work its services (See WorkbenchCircuitServices).</summary>
public sealed class WorkbenchCircuitServicesHandler(IServiceProvider services, WorkbenchCircuitServices circuit) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next)
        => async context =>
        {
            circuit.Services = services;
            await next(context);
        };
}
