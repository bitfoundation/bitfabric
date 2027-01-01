using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Licensing;

/// <summary>bit Fabric's two endpoints bit calls for a license. Neither gives one when bit Fabric can't be reached.</summary>
public sealed class LicenseServer(LicenseOptions options, CliLog log)
{
    public const string TrialPath = "api/v1/License/Trial";

    public const string ClaimPath = "api/v1/License/Claim";

    /// <summary>
    /// A new project's trial, which <c>bit new</c> asks for right after the project's first commit. <paramref name="ci"/>
    /// names the CI it runs in (See CliEnvironment.CiName), and is left out elsewhere: bit Fabric only keeps the trials made
    /// in CI out of its figures. <paramref name="options"/> are the template options the project was made with, left out
    /// while telemetry is off (See ProjectSteps.TrialLicenseAsync), so bit Fabric learns which parts of bit Boilerplate
    /// projects use. The trial, and what it allows, is the same either way. It also names this bit's version and the
    /// project's bit Boilerplate version. When bit Fabric refuses one, its reason comes instead.
    /// </summary>
    public Task<(string? License, string? Refusal)> TrialAsync(Guid project, string name, string commit, string? ci, string? templateVersion, IReadOnlyDictionary<string, string>? options, CancellationToken cancellationToken)
    {
        var request = new JsonObject { ["project"] = project.ToString("D"), ["name"] = name, ["commit"] = commit, ["cliVersion"] = BuildInfo.Version };

        if (ci is not null)
        {
            request["ci"] = ci;
        }

        if (templateVersion is not null)
        {
            request["templateVersion"] = templateVersion;
        }

        if (options is { Count: > 0 })
        {
            request["options"] = new JsonObject(options.Select(option => KeyValuePair.Create(option.Key, (JsonNode?)option.Value)));
        }

        var body = request.ToJsonString();

        return SendAsync(new HttpRequestMessage(HttpMethod.Post, TrialPath) { Content = new StringContent(body, Encoding.UTF8, "application/json") }, cancellationToken);
    }

    /// <summary>The license the license page issued with <paramref name="code"/>; null until then.</summary>
    public async Task<string?> ClaimAsync(string code, CancellationToken cancellationToken)
    {
        return (await SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{ClaimPath}?code={Uri.EscapeDataString(code)}"), cancellationToken)).License;
    }

    private async Task<(string? License, string? Refusal)> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var ownHandler = options.Http is null ? new HttpClientHandler() : null;
        using var http = new HttpClient(options.Http ?? ownHandler!, disposeHandler: false) { BaseAddress = new Uri(LicenseOptions.ApiAddress), Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"bit-cli/{BuildInfo.Version}");

        try
        {
            using (request)
            using (var response = await http.SendAsync(request, cancellationToken))
            {
                if (response.IsSuccessStatusCode is false)
                {
                    log.Write($"bit Fabric answered {request.RequestUri?.GetLeftPart(UriPartial.Path)} with {(int)response.StatusCode}.");

                    if (response.StatusCode is not HttpStatusCode.Conflict)
                        return default;
                }

                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

                return response.IsSuccessStatusCode ? (Text("license"), null) : (null, Text("title"));

                string? Text(string name) => json.RootElement.ValueKind is JsonValueKind.Object && json.RootElement.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() : null;
            }
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException && cancellationToken.IsCancellationRequested is false)
        {
            log.Write($"bit Fabric couldn't be reached for {request.RequestUri?.GetLeftPart(UriPartial.Path)}: {exp.Message}");
            return default;
        }
    }
}
