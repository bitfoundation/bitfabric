using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Cli.Sharing;

/// <summary>
/// Checks what Cloudflare's sign-in for quick tunnels, at login.trycloudflare.com, posts back once a visitor typed the code it
/// emailed them: an ES256 token, signed with a key Cloudflare publishes, that names the visitor's address and is bound to one
/// link and one sign-in. It makes the checks cloudflared's own --allowed-mail makes (quicktunnelauth/assertion.go and jwks.go
/// in cloudflared 2026.12.0).
/// </summary>
public sealed class CloudflareSignIn(HttpMessageHandler http, TimeProvider time)
{
    public const string AuthorizeAddress = "https://login.trycloudflare.com/authorize";

    public const string KeysAddress = "https://login.trycloudflare.com/.well-known/jwks.json";

    public const string Issuer = "https://login.trycloudflare.com";

    public const string Audience = "cloudflared-quick-tunnel";

    public const string AssertionType = "quick_tunnel_auth";

    public const int StateSize = 32;

    private static readonly TimeSpan MaxLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan KeysKept = TimeSpan.FromHours(24);
    private static readonly TimeSpan KeysAskedAtMostEvery = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim fetching = new(1, 1);
    private Dictionary<string, ECDsa> keys = [];
    private DateTimeOffset keysFetched = DateTimeOffset.MinValue;
    private DateTimeOffset keysAsked = DateTimeOffset.MinValue;

    /// <summary>A sign-in's state as bit share makes it: 32 random bytes, in base64url without padding.</summary>
    public static bool IsState(string? state)
    {
        if (string.IsNullOrEmpty(state) || Base64Url.IsValid(state, out var length) is false || length != StateSize)
            return false;

        return Base64Url.EncodeToString(Base64Url.DecodeFromChars(state)) == state;
    }

    /// <summary>
    /// Who Cloudflare vouches for in <paramref name="assertion"/>, a sign-in it made for <paramref name="hostname"/> with
    /// <paramref name="state"/>.
    /// </summary>
    /// <exception cref="SignInRefusedException">The assertion isn't one Cloudflare made for this sign-in, or it expired.</exception>
    public async Task<VerifiedVisitor> VerifyAsync(string assertion, string hostname, string state, CancellationToken cancellationToken)
    {
        if (IsState(state) is false)
            throw new SignInRefusedException("the sign-in's state is malformed");

        var parts = assertion.Split('.');

        if (parts.Length != 3 || parts.Any(p => p.Length == 0))
            throw new SignInRefusedException("it isn't a signed token");

        using var header = ParseJson(parts[0], "header");
        var root = header.RootElement;

        if (Text(root, "alg") is not "ES256")
            throw new SignInRefusedException("it isn't signed with ES256");

        if (Text(root, "typ") is not "JWT")
            throw new SignInRefusedException("its type isn't JWT");

        if (root.TryGetProperty("jwk", out _) || root.TryGetProperty("crit", out _))
            throw new SignInRefusedException("its header carries a key or critical extensions");

        if (Text(root, "kid") is not { } keyId || IsKeyId(keyId) is false)
            throw new SignInRefusedException("its key id is malformed");

        var signature = Decode(parts[2], "signature");
        var key = await KeyAsync(keyId, cancellationToken);

        if (signature.Length != 64 || key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), signature, HashAlgorithmName.SHA256) is false)
            throw new SignInRefusedException("its signature doesn't match Cloudflare's key");

        using var payload = ParseJson(parts[1], "payload");
        return Claims(payload.RootElement, hostname, state, time.GetUtcNow());
    }

    private static VerifiedVisitor Claims(JsonElement claims, string hostname, string state, DateTimeOffset now)
    {
        if (claims.ValueKind is not JsonValueKind.Object)
            throw new SignInRefusedException("its claims aren't an object");

        if (Text(claims, "iss") is not Issuer)
            throw new SignInRefusedException("Cloudflare's sign-in didn't issue it");

        if (Audiences(claims).Contains(Audience) is false)
            throw new SignInRefusedException("it isn't meant for a quick tunnel");

        var issuedAt = Time(claims, "iat") ?? throw new SignInRefusedException("it has no issued-at time");
        var expiresAt = Time(claims, "exp") ?? throw new SignInRefusedException("it has no expiry");
        var identityExpiresAt = Time(claims, "identity_exp") ?? throw new SignInRefusedException("it has no expiry for the visitor's sign-in");

        if (claims.TryGetProperty("nbf", out _))
        {
            var notBefore = Time(claims, "nbf") ?? throw new SignInRefusedException("its not-before time is malformed");

            if (now + ClockSkew < notBefore)
                throw new SignInRefusedException("it isn't valid yet");
        }

        if (now + ClockSkew < issuedAt)
            throw new SignInRefusedException("it was issued in the future");

        if (now >= expiresAt)
            throw new SignInRefusedException("it expired");

        if (issuedAt > expiresAt || expiresAt > issuedAt + MaxLifetime)
            throw new SignInRefusedException("its lifetime is longer than a sign-in's");

        if (Text(claims, "type") is not AssertionType)
            throw new SignInRefusedException("it isn't a quick tunnel sign-in");

        if (Text(claims, "callback_host") != hostname)
            throw new SignInRefusedException("it was made for another link");

        if (Text(claims, "state") is not { } claimedState || CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(claimedState), Encoding.ASCII.GetBytes(state)) is false)
            throw new SignInRefusedException("it was made for another sign-in");

        if (Visitor(Text(claims, "email")) is not { } visitor)
            throw new SignInRefusedException("its email address is malformed");

        if (now >= identityExpiresAt)
            throw new SignInRefusedException("the visitor's sign-in expired");

        if (expiresAt > identityExpiresAt)
            throw new SignInRefusedException("it outlives the visitor's sign-in");

        return visitor;
    }

    /// <summary>A bare email address, in lower case, with an ASCII domain, as cloudflared accepts one.</summary>
    public static VerifiedVisitor? Visitor(string? claimed)
    {
        var email = claimed?.Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(email) || MailAddress.TryCreate(email, out var address) is false || address.Address != email || address.DisplayName.Length > 0)
            return null;

        try
        {
            return new IdnMapping().GetAscii(address.Host) == address.Host ? new VerifiedVisitor(email, address.Host) : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private async Task<ECDsa> KeyAsync(string keyId, CancellationToken cancellationToken)
    {
        await fetching.WaitAsync(cancellationToken);

        try
        {
            var now = time.GetUtcNow();
            var stale = now - keysFetched >= KeysKept;

            // An unknown key id fetches the keys again at most once a minute, so made-up ids don't make every request ask Cloudflare
            if (stale || (keys.ContainsKey(keyId) is false && now - keysAsked >= KeysAskedAtMostEvery))
            {
                keysAsked = now;
                keys = await FetchKeysAsync(cancellationToken);
                keysFetched = now;
            }

            return keys.TryGetValue(keyId, out var key) ? key : throw new SignInRefusedException("it's signed with a key Cloudflare doesn't publish");
        }
        finally
        {
            fetching.Release();
        }
    }

    private async Task<Dictionary<string, ECDsa>> FetchKeysAsync(CancellationToken cancellationToken)
    {
        using var client = new HttpClient(http, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 1 << 20 };
        byte[] body;

        try
        {
            using var response = await client.GetAsync(KeysAddress, cancellationToken);

            if (response.StatusCode is not HttpStatusCode.OK)
                throw new SignInRefusedException($"Cloudflare's keys answered {(int)response.StatusCode}");

            body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception exp) when (exp is HttpRequestException || (exp is TaskCanceledException && cancellationToken.IsCancellationRequested is false))
        {
            throw new SignInRefusedException($"Cloudflare's keys couldn't be fetched: {exp.Message}");
        }

        try
        {
            return ParseKeys(body);
        }
        catch (Exception exp) when (exp is JsonException or FormatException or CryptographicException or InvalidOperationException)
        {
            throw new SignInRefusedException("Cloudflare's keys are malformed");
        }
    }

    /// <summary>Cloudflare's published keys, each a P-256 public key for ES256 signatures, or none of them if one isn't.</summary>
    public static Dictionary<string, ECDsa> ParseKeys(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        var parsed = new Dictionary<string, ECDsa>(StringComparer.Ordinal);

        foreach (var key in document.RootElement.GetProperty("keys").EnumerateArray())
        {
            if (Text(key, "kid") is not { } keyId || IsKeyId(keyId) is false || parsed.ContainsKey(keyId))
                throw new InvalidOperationException("A key's id is missing, malformed or repeated.");

            if (Text(key, "kty") is not "EC" || Text(key, "crv") is not "P-256" || Text(key, "alg") is not "ES256" || Text(key, "use") is not "sig" || key.TryGetProperty("d", out _))
                throw new InvalidOperationException($"Key {keyId} isn't a P-256 public key for ES256 signatures.");

            var x = Base64Url.DecodeFromChars(Text(key, "x"));
            var y = Base64Url.DecodeFromChars(Text(key, "y"));

            if (x.Length != 32 || y.Length != 32)
                throw new InvalidOperationException($"Key {keyId} isn't a P-256 point.");

            parsed[keyId] = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = x, Y = y } });
        }

        return parsed.Count > 0 ? parsed : throw new InvalidOperationException("There are no keys.");
    }

    private static bool IsKeyId(string keyId) => keyId.Length is > 0 and <= 128 && keyId.Trim() == keyId;

    private static IEnumerable<string> Audiences(JsonElement claims) => claims.TryGetProperty("aud", out var audience)
        ? audience.ValueKind switch
        {
            JsonValueKind.String => [audience.GetString()!],
            JsonValueKind.Array => audience.EnumerateArray().Where(a => a.ValueKind is JsonValueKind.String).Select(a => a.GetString()!),
            _ => []
        }
        : [];

    private static string? Text(JsonElement element, string name) => element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Time(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.Number
        ? DateTimeOffset.FromUnixTimeSeconds(value.TryGetInt64(out var seconds) ? seconds : (long)Math.Floor(value.GetDouble()))
        : null;

    private static JsonDocument ParseJson(string part, string what)
    {
        try
        {
            return JsonDocument.Parse(Decode(part, what));
        }
        catch (JsonException)
        {
            throw new SignInRefusedException($"its {what} isn't JSON");
        }
    }

    private static byte[] Decode(string part, string what)
    {
        try
        {
            return Base64Url.DecodeFromChars(part);
        }
        catch (FormatException)
        {
            throw new SignInRefusedException($"its {what} isn't base64url");
        }
    }
}

/// <summary>A visitor Cloudflare's sign-in vouched for: their address, in lower case, and its domain.</summary>
public sealed record VerifiedVisitor(string Email, string Domain);

/// <summary>Why a sign-in Cloudflare posted back isn't let in.</summary>
public sealed class SignInRefusedException(string reason) : Exception(reason);
