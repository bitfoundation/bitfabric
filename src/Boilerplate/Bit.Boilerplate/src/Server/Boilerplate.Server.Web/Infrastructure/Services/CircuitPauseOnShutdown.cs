using System.Collections.Concurrent;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Server.Web.Infrastructure.Services;

/// <summary>
/// Asks every connected page to pause its circuit when the server stops, as on a deployment or an app pool restart: the
/// page keeps the circuit's state and resumes it on the server that answers next (reconnect.ts), rather than the reconnect
/// being rejected and the page reloading. A server that crashes or is killed still ends in a reload.
/// </summary>
public sealed class CircuitPauseOnShutdown
{
    /// <summary>How long a stopping server waits for its pages to pause, well within the host's 30 second shutdown.</summary>
    private static readonly TimeSpan pauseTimeout = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, Circuit> connectedCircuits = new();
    private readonly TaskCompletionSource allDisconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ILogger<CircuitPauseOnShutdown> logger;
    private volatile bool isStopping;

    public CircuitPauseOnShutdown(IHostApplicationLifetime lifetime, ILogger<CircuitPauseOnShutdown> logger)
    {
        this.logger = logger;
        lifetime.ApplicationStopping.Register(PauseConnectedCircuits);
    }

    private void PauseConnectedCircuits()
    {
        isStopping = true;

        if (connectedCircuits.IsEmpty)
            return;

        try
        {
            // A page that paused drops its connection, so the server is done once none is connected.
            var pauseRequests = connectedCircuits.Values.Select(circuit => (Task)circuit.RequestCircuitPauseAsync());
            Task.WhenAll(pauseRequests.Append(allDisconnected.Task)).Wait(pauseTimeout);
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Not every page paused its circuit before the server stopped.");
        }
    }

    private void Connected(Circuit circuit) => connectedCircuits[circuit.Id] = circuit;

    private void Disconnected(Circuit circuit)
    {
        connectedCircuits.TryRemove(circuit.Id, out _);

        if (isStopping && connectedCircuits.IsEmpty)
        {
            allDisconnected.TrySetResult();
        }
    }

    public sealed class Handler(CircuitPauseOnShutdown pauseOnShutdown) : CircuitHandler
    {
        public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            pauseOnShutdown.Connected(circuit);
            return Task.CompletedTask;
        }

        public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            pauseOnShutdown.Disconnected(circuit);
            return Task.CompletedTask;
        }
    }
}
