using System.Text.Json.Nodes;
using System.Net.Http.Headers;

namespace Boilerplate.Server.Api.Infrastructure.Services;

/// <summary>
/// Sends a code with the WhatsApp Business Platform's Authentication template, whose text is Meta's own ("123456 is your
/// verification code") with a button that copies the code:
/// https://developers.facebook.com/documentation/business-messaging/whatsapp/templates/authentication-templates/copy-code-button-authentication-templates/
/// The call only says Meta accepted the message: a number without WhatsApp fails later, on Meta's webhook, which the app
/// doesn't take, and isn't charged.
/// </summary>
public partial class WhatsAppCodeSender
{
    public const string HttpClientName = "WhatsApp";
    public const string GraphApiAddress = "https://graph.facebook.com/v27.0/";

    [AutoInject] private ServerApiSettings appSettings = default!;
    [AutoInject] private IHttpClientFactory httpClientFactory = default!;
    [AutoInject] private ILogger<WhatsAppCodeSender> logger = default!;

    public async Task<PhoneCodeSendResult> Send(string phoneNumber, string code, CancellationToken cancellationToken)
    {
        var language = LanguageOf(CultureInfo.CurrentUICulture);

        var (succeeded, errorCode, error) = await SendTemplate(phoneNumber, code, language, cancellationToken);

        // 132001: the template has no translation in that language yet.
        if (succeeded is false && errorCode is 132001 && language is not "en")
        {
            (succeeded, errorCode, error) = await SendTemplate(phoneNumber, code, "en", cancellationToken);
        }

        if (succeeded)
            return PhoneCodeSendResult.Sent;

        LogSendFailed(logger, errorCode, error);

        return PhoneCodeSendResult.Unavailable;
    }

    /// <summary>Meta's language code for the app's culture: ar, da, de, en, es, fa, fr, hi, nl, sv or zh_CN.</summary>
    public static string LanguageOf(CultureInfo culture)
    {
        return culture.TwoLetterISOLanguageName is "zh" ? "zh_CN" : culture.TwoLetterISOLanguageName;
    }

    private async Task<(bool Succeeded, int? ErrorCode, string? Error)> SendTemplate(string phoneNumber, string code, string language, CancellationToken cancellationToken)
    {
        var whatsApp = appSettings.WhatsApp!;

        var body = new JsonObject
        {
            ["messaging_product"] = "whatsapp",
            ["recipient_type"] = "individual",
            ["to"] = phoneNumber,
            ["type"] = "template",
            ["template"] = new JsonObject
            {
                ["name"] = whatsApp.TemplateName,
                ["language"] = new JsonObject { ["code"] = language },
                ["components"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["type"] = "body",
                        ["parameters"] = new JsonArray { new JsonObject { ["type"] = "text", ["text"] = code } }
                    },
                    // The copy-code button carries the code again.
                    new JsonObject
                    {
                        ["type"] = "button",
                        ["sub_type"] = "url",
                        ["index"] = "0",
                        ["parameters"] = new JsonArray { new JsonObject { ["type"] = "text", ["text"] = code } }
                    }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{GraphApiAddress}{whatsApp.PhoneNumberId}/messages")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", whatsApp.AccessToken);

        try
        {
            using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode)
                return (true, null, null);

            var error = (JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken)) as JsonObject)?["error"];

            return (false, (int?)error?["code"], (string?)error?["message"] ?? response.StatusCode.ToString());
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException && cancellationToken.IsCancellationRequested is false)
        {
            return (false, null, exp.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "WhatsApp refused a code: {errorCode} {error}.")]
    private static partial void LogSendFailed(ILogger logger, int? errorCode, string? error);
}
