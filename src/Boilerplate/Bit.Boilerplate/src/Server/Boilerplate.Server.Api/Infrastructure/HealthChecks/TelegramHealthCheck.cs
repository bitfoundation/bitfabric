using System.Text.Json.Nodes;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Boilerplate.Server.Api.Infrastructure.HealthChecks;

/// <summary>
/// Asks Telegram's Gateway about a request that doesn't exist: a bad token is refused as such, and any other answer means
/// the token works. It reads nothing and sends nothing, as the Gateway documents no free call that checks the token:
/// https://core.telegram.org/gateway/api#checkverificationstatus
/// </summary>
public partial class TelegramHealthCheck : IHealthCheck
{
    [AutoInject] private TelegramCodeSender telegramCodeSender = default!;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var (ok, error) = await telegramCodeSender.Call("checkVerificationStatus", new JsonObject { ["request_id"] = $"health-check-{Guid.NewGuid():N}" }, cancellationToken);

            return ok || TelegramCodeSender.IsAccountError(error) is false
                ? HealthCheckResult.Healthy("Telegram's Gateway accepts the token.")
                : new HealthCheckResult(context.Registration.FailureStatus, $"Telegram's Gateway refused the token: {error ?? "no answer"}.");
        }
        catch (Exception exp)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "Telegram health check failed.", exp);
        }
    }
}
