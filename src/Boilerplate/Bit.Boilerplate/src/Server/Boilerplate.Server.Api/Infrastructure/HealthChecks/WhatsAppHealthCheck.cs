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

            var canSendMessage = (string?)JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))?["health_status"]?["can_send_message"];

            return canSendMessage is "AVAILABLE"
                ? HealthCheckResult.Healthy("The WhatsApp business number can send.")
                : new HealthCheckResult(context.Registration.FailureStatus, $"The WhatsApp business number's sending is {canSendMessage}.");
        }
        catch (Exception exp)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "WhatsApp health check failed.", exp);
        }
    }
}
