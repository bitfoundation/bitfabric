using System.Buffers.Text;

namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// The origins a passkey's client data may carry. A browser writes the page's origin, and Windows and Apple's apis
/// write <c>https://&lt;rp id&gt;</c>. Android writes <c>android:apk-key-hash:&lt;the app's signing certificate&gt;</c>, and
/// those come from the web app's own assetlinks.json: the certificates of every app it lets use its passkeys
/// (<c>delegate_permission/common.get_login_creds</c>). Outside Development a loopback web app address gets none, as any
/// program on the device can serve a page on localhost.
/// </summary>
public class WebAuthnOrigins(JsonElement assetLinks)
{
    private readonly string[] androidOrigins = AndroidOrigins(assetLinks);

    /// <summary>
    /// The assetlinks.json the build embeds from Client.Web's wwwroot/.well-known, which the CD writes for the
    /// environment's own app before it builds.
    /// </summary>
    public static WebAuthnOrigins FromEmbeddedAssetLinks()
    {
        using var stream = typeof(WebAuthnOrigins).Assembly.GetManifestResourceStream("assetlinks.json")
            ?? throw new InvalidOperationException("The assetlinks.json resource is missing.");

        using var document = JsonDocument.Parse(stream);

        return new(document.RootElement);
    }

    public HashSet<string> For(Uri webAppUrl, bool isDevelopment) => webAppUrl.IsLoopback && isDevelopment is false
        ? []
        : [webAppUrl.GetLeftPart(UriPartial.Authority), $"https://{webAppUrl.Host}", .. androidOrigins];

    public static string[] AndroidOrigins(JsonElement statements) => [.. statements.EnumerateArray()
        .Where(statement => statement.TryGetProperty("relation", out var relations)
                            && relations.EnumerateArray().Any(relation => relation.GetString() is "delegate_permission/common.get_login_creds"))
        .Select(statement => statement.TryGetProperty("target", out var target) ? target : default)
        .Where(target => target.ValueKind is JsonValueKind.Object
                         && target.TryGetProperty("namespace", out var targetNamespace) && targetNamespace.GetString() is "android_app"
                         && target.TryGetProperty("sha256_cert_fingerprints", out _))
        .SelectMany(target => target.GetProperty("sha256_cert_fingerprints").EnumerateArray())
        .Select(fingerprint => $"android:apk-key-hash:{Base64Url.EncodeToString(Convert.FromHexString(fingerprint.GetString()!.Replace(":", "")))}")
        .Distinct()];
}
