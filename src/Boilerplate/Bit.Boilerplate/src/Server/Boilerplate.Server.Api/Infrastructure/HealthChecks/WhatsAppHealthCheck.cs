using System.Text.Json.Nodes;
using System.Net.Http.Headers;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Boilerplate.Server.Api.Infrastructure.HealthChecks;

/// <summary>
/// Reads the business number's health status, which says whether it can send, across the number, the account, the
/// business, the app and the template. It sends nothing and costs nothing:
/// https://developers.facebook.com/documentation/business-messaging/whatsapp/support/health-status/
/// </summary>
public partial class WhatsAppHealthCheck : IHealthCheck
{
    [AutoInject] private ServerApiSettings appSettings = default!;
    [AutoInject] private IHttpClientFactory httpClientFactory = default!;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var whatsApp = appSettings.WhatsApp!;

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{WhatsAppCodeSender.GraphApiAddress}{whatsApp.PhoneNumberId}?fields=health_status");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", whatsApp.AccessToken);

            using var response = await httpClientFactory.CreateClient(WhatsAppCodeSender.HttpClientName).SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var healthStatus = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))?["health_status"];
            var canSendMessage = (string?)healthStatus?["can_send_message"];

            // Meta gives a limited entity's reasons in additional_info, and a blocked one's in errors.
            var entities = healthStatus?["entities"]?.AsArray() ?? [];
            string?[] reasons = [.. entities.SelectMany(entity => entity?["additional_info"]?.AsArray() ?? []).Select(info => (string?)info),
                                 .. entities.SelectMany(entity => entity?["errors"]?.AsArray() ?? []).Select(error => (string?)error?["error_description"])];
            var description = $"The WhatsApp business number's sending is {canSendMessage}. {string.Join(' ', reasons)}".TrimEnd();

            // A LIMITED number still sends, such as fewer messages a day until Meta approves its display name.
            return canSendMessage is "AVAILABLE" or "LIMITED"
                ? HealthCheckResult.Healthy(description)
                : new HealthCheckResult(context.Registration.FailureStatus, description);
        }
        catch (Exception exp)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "WhatsApp health check failed.", exp);
        }
    }
}
