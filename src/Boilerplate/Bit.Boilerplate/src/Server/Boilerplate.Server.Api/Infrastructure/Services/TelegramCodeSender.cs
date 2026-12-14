using System.Text.Json.Nodes;
using System.Net.Http.Headers;

namespace Boilerplate.Server.Api.Infrastructure.Services;

/// <summary>
/// Sends a code with Telegram's Gateway API, from Telegram's own "Verification Codes" account to the phone number, with no
/// bot and nothing the user has to start first: https://core.telegram.org/gateway/api#sendverificationmessage
/// A number that can't get codes there is refused at once, and isn't charged.
/// </summary>
public partial class TelegramCodeSender
{
    public const string HttpClientName = "Telegram";
    public const string GatewayAddress = "https://gatewayapi.telegram.org/";

    [AutoInject] private ServerApiSettings appSettings = default!;
    [AutoInject] private IHttpClientFactory httpClientFactory = default!;
    [AutoInject] private ILogger<TelegramCodeSender> logger = default!;

    /// <summary>
    /// <paramref name="timeToLive"/> is how long the code stays valid: Telegram refunds a message not delivered within it,
    /// between 30 seconds and an hour.
    /// </summary>
    public async Task<PhoneCodeSendResult> Send(string phoneNumber, string code, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["phone_number"] = phoneNumber,
            ["code"] = code,
            ["ttl"] = (int)Math.Clamp(timeToLive.TotalSeconds, 30, 3600)
        };

        var (ok, error) = await Call("sendVerificationMessage", body, cancellationToken);

        if (ok)
            return PhoneCodeSendResult.Sent;

        // Telegram names no error for a number without Telegram, so whatever isn't the app's own account is the number's.
        if (IsAccountError(error))
        {
            if (error is not null) // Call logged the rest.
            {
                LogAccountError(logger, error);
            }

            return PhoneCodeSendResult.Unavailable;
        }

        LogNumberRefused(logger, error);
        return PhoneCodeSendResult.NoAccount;
    }

    /// <summary>The token, the balance, a flood limit or Telegram's own failure: the app's side, not the number's.</summary>
    public static bool IsAccountError(string? error)
    {
        return error is null ||
               error.StartsWith("ACCESS_TOKEN", StringComparison.Ordinal) ||
               error.Contains("BALANCE", StringComparison.Ordinal) ||
               error.Contains("FLOOD", StringComparison.Ordinal) ||
               error.Contains("INTERNAL", StringComparison.Ordinal);
    }

    /// <summary>
    /// Telegram answers HTTP 200 with <c>ok: false</c> and an error string, even for a bad token. Any other failure is
    /// logged here and returned without an error string.
    /// </summary>
    public async Task<(bool Ok, string? Error)> Call(string method, JsonObject body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{GatewayAddress}{method}")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", appSettings.Telegram!.AccessToken);

        try
        {
            using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);

            var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken)) as JsonObject;

            if (response.IsSuccessStatusCode && (bool?)answer?["ok"] is true)
                return (true, null);

            var error = (string?)answer?["error"];

            if (error is null)
            {
                LogAccountError(logger, $"HTTP {(int)response.StatusCode}");
            }

            return (false, error);
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException && cancellationToken.IsCancellationRequested is false)
        {
            LogAccountError(logger, exp.Message);
            return (false, null);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Telegram's Gateway refused the app: {error}.")]
    private static partial void LogAccountError(ILogger logger, string? error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Telegram's Gateway can't send a code to this number: {error}.")]
    private static partial void LogNumberRefused(ILogger logger, string? error);
}
