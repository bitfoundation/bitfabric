using System.Diagnostics;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// Sends an external api's request (See <see cref="ExternalApiAttribute"/>) without the trace context (<c>traceparent</c>,
/// <c>tracestate</c>), and hands every other one to the propagator it wraps. In the browser, a server whose CORS answer
/// doesn't name such a header, as GitHub's doesn't, has the whole request refused. Client.Web's Program sets it as
/// <see cref="DistributedContextPropagator.Current"/> before any <see cref="HttpClient"/> is made, since each handler keeps
/// the propagator it finds when it is made.
/// </summary>
public class TraceContextPropagator(DistributedContextPropagator inner) : DistributedContextPropagator
{
    public override IReadOnlyCollection<string> Fields => inner.Fields;

    public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
    {
        if (carrier is HttpRequestMessage request && request.HasExternalApiAttribute())
            return;

        inner.Inject(activity, carrier, setter);
    }

    public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
        => inner.ExtractTraceIdAndState(carrier, getter, out traceId, out traceState);

    public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
        => inner.ExtractBaggage(carrier, getter);
}
