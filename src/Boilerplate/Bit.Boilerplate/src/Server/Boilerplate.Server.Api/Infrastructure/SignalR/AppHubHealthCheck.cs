using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;

namespace Boilerplate.Server.Api.Infrastructure.SignalR;

/// <summary>
/// Connects to the app's own hub at its public address (See <c>HealthChecks:AppHubAddress</c> in appsettings.json) over a
/// WebSocket, as the app does. A CDN or a reverse proxy with WebSockets turned off lets every other request through, so
/// nothing else reports it.
/// </summary>
public class AppHubHealthCheck(string apiAddress) : IHealthCheck
{
    public static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(10);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (WebsiteHealthCheck.TryGetAddress(apiAddress, out var address) is false)
            return new HealthCheckResult(context.Registration.FailureStatus, "HealthChecks:AppHubAddress is not an http or https address.");

        var hubAddress = new UriBuilder(address)
        {
            Scheme = address.Scheme is "http" ? "ws" : "wss",
            Path = $"{address.AbsolutePath.TrimEnd('/')}/app-hub"
        }.Uri;

        return await ProblemOf(hubAddress, cancellationToken) is { } problem
            ? new HealthCheckResult(context.Registration.FailureStatus, problem)
            : HealthCheckResult.Healthy("The hub answers over a WebSocket");
    }

    /// <summary>
    /// Null when the hub accepts a connection, otherwise what went wrong, as the report shows it.
    /// </summary>
    private static async Task<string?> ProblemOf(Uri hubAddress, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);
        var startedAt = Stopwatch.GetTimestamp();

        using var webSocket = new ClientWebSocket();
        webSocket.Options.CollectHttpResponseDetails = true;
        webSocket.Options.SetRequestHeader("User-Agent", WebsiteHealthCheck.UserAgent);

        try
        {
            await webSocket.ConnectAsync(hubAddress, timeout.Token);

            var request = new ArrayBufferWriter<byte>();
            HandshakeProtocol.WriteRequestMessage(new("json", 1), request);
            await webSocket.SendAsync(request.WrittenMemory, WebSocketMessageType.Text, endOfMessage: true, timeout.Token);

            var buffer = new byte[1024];
            var received = await webSocket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
            var answer = new ReadOnlySequence<byte>(buffer, 0, received.Count);

            if (HandshakeProtocol.TryParseResponseMessage(ref answer, out var handshake) is false)
                return "The WebSocket opened, but the hub didn't accept the connection.";

            if (string.IsNullOrEmpty(handshake.Error) is false)
                return $"The hub refused the connection: {handshake.Error}";

            await webSocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, statusDescription: null, timeout.Token);

            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            return $"No answer within {Stopwatch.GetElapsedTime(startedAt).TotalSeconds:0.#} seconds.";
        }
        catch (WebSocketException) when (webSocket.HttpStatusCode is not (0 or HttpStatusCode.SwitchingProtocols))
        {
            var status = $"{(int)webSocket.HttpStatusCode} {webSocket.HttpStatusCode}";

            return webSocket.HttpResponseHeaders?.TryGetValue("cf-mitigated", out var mitigated) is true && mitigated.Contains("challenge")
                ? $"{status}: {WebsiteHealthCheck.CloudflareChallenge}"
                : $"{status} instead of a WebSocket. Turn WebSockets on in the CDN and the reverse proxy in front of the api.";
        }
        catch (WebSocketException exception)
        {
            return exception.InnerException is HttpRequestException requestException ? WebsiteHealthCheck.ReasonOf(requestException) : exception.Message;
        }
        catch (InvalidDataException exception)
        {
            return $"The WebSocket opened, but what answered isn't the hub: {exception.Message}";
        }
    }
}
