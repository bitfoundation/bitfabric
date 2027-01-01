using System.Buffers.Binary;
using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Yarp.ReverseProxy.Forwarder;

namespace Bit.Cli.Sharing;

/// <summary>
/// What a bit share link with --allowed-mail reaches the shared address through: a server on this machine, between cloudflared
/// and the address, that lets a request through only with a session it gave once Cloudflare's sign-in vouched for an allowed
/// address (See <see cref="CloudflareSignIn"/>), and sends everyone else to that sign-in. cloudflared's own --allowed-mail does
/// the same, but ends the session when Cloudflare's sign-in says the visitor's identity expires, a few seconds after it
/// (cloudflare/cloudflared#1752), so the visitor signed in again on the next page. This one keeps them for
/// <see cref="SessionLength"/>, the most cloudflared keeps them for.
/// </summary>
public sealed class SignInGate : IAsyncDisposable
{
    public static readonly TimeSpan SessionLength = TimeSpan.FromHours(4);

    /// <summary>Where Cloudflare's sign-in posts back to, on the link's own name, as it does for cloudflared.</summary>
    public const string CallbackPath = "/.cloudflared/qt-auth/callback";

    public const string SessionCookie = "__Host-bit-share-session";

    public const string StateCookiePrefix = "__Secure-bit-share-state-";

    private const string NotCached = "private, no-store";

    private const int MaxCallbackBytes = 4 * 1024;
    private const int MaxStateCookieBytes = 4 * 1024;
    private const int NonceSize = 16;

    private static readonly TimeSpan SignInWait = TimeSpan.FromMinutes(10);
    private static readonly ForwarderRequestConfig Forwarding = new() { ActivityTimeout = Timeout.InfiniteTimeSpan };

    private readonly WebApplication app;
    private readonly HttpMessageInvoker origin;
    private readonly IHttpForwarder forwarder;
    private readonly string destination;
    private readonly string hostname;
    private readonly HashSet<string> emails;
    private readonly HashSet<string> domains;
    private readonly CloudflareSignIn signIn;
    private readonly TimeProvider time;
    private readonly Action<string> log;
    private readonly byte[] sessionKey = RandomNumberGenerator.GetBytes(32);
    private readonly byte[] stateKey = RandomNumberGenerator.GetBytes(32);

    private SignInGate(WebApplication app, Uri target, string hostname, IEnumerable<string> allowedMail, CloudflareSignIn signIn, TimeProvider time, Action<string> log)
    {
        this.app = app;
        this.hostname = hostname.ToLowerInvariant();
        this.signIn = signIn;
        this.time = time;
        this.log = log;
        destination = target.GetLeftPart(UriPartial.Authority);
        forwarder = app.Services.GetRequiredService<IHttpForwarder>();

        var rules = allowedMail.Select(m => m.Trim().ToLowerInvariant()).ToList();
        emails = rules.Where(r => r.StartsWith("*@", StringComparison.Ordinal) is false).ToHashSet(StringComparer.Ordinal);
        domains = rules.Where(r => r.StartsWith("*@", StringComparison.Ordinal)).Select(r => r[2..]).ToHashSet(StringComparer.Ordinal);

        // As cloudflared reaches an https address on this machine, without checking its development certificate
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            EnableMultipleHttp2Connections = true,
            ActivityHeadersPropagator = null,
            ConnectTimeout = TimeSpan.FromSeconds(15)
        };

        if (target.Scheme == Uri.UriSchemeHttps && target.IsLoopback)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        }

        origin = new HttpMessageInvoker(handler, disposeHandler: true);
    }

    /// <summary>Where cloudflared reaches it, on this machine only.</summary>
    public Uri Address { get; private set; } = null!;

    /// <param name="target">The shared address, which a visitor reaches once signed in.</param>
    /// <param name="hostname">The link's name, such as calm-river-forty-two.trycloudflare.com.</param>
    /// <param name="allowedMail">The email addresses, or <c>*@domain</c>s, let in.</param>
    /// <param name="log">Told why a sign-in wasn't let in.</param>
    public static async Task<SignInGate> StartAsync(Uri target, string hostname, IEnumerable<string> allowedMail, CloudflareSignIn signIn, TimeProvider time, Action<string> log, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = Environments.Production });

        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, 0);
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = null;
        });

        builder.Services.AddHttpForwarder();

        var app = builder.Build();
        var gate = new SignInGate(app, target, hostname, allowedMail, signIn, time, log);
        app.Run(gate.HandleAsync);

        await app.StartAsync(cancellationToken);
        gate.Address = new Uri(app.Urls.First());

        return gate;
    }

    public async ValueTask DisposeAsync()
    {
        // Doesn't wait for open connections, such as a WebSocket's, which cloudflared ended already
        using (var quickly = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
        {
            await app.StopAsync(quickly.Token);
        }

        await app.DisposeAsync();
        origin.Dispose();
    }

    private async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;

        if (request.Path.Value == CallbackPath)
        {
            await CallbackAsync(context);
            return;
        }

        if (HasSession(request))
        {
            await ForwardAsync(context);
            return;
        }

        Isolate(context.Response.Headers);

        if (HttpMethods.IsGet(request.Method) is false && HttpMethods.IsHead(request.Method) is false)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (IsLinkHost(request) is false || ReturnPath(context) is not { } returnPath)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CloudflareSignIn.StateSize));
        var expires = time.GetUtcNow() + SignInWait;
        var cookie = Seal(stateKey, [.. Seconds(expires), .. Encoding.ASCII.GetBytes(state), .. Encoding.UTF8.GetBytes(returnPath)]);

        if (cookie.Length > MaxStateCookieBytes)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // Cloudflare's sign-in posts back from another site, as trycloudflare.com is a public suffix, which only SameSite=None lets the cookie along
        context.Response.Cookies.Append(StateCookiePrefix + state, cookie, new CookieOptions { Path = CallbackPath, Expires = expires, MaxAge = SignInWait, Secure = true, HttpOnly = true, SameSite = SameSiteMode.None });
        context.Response.Redirect($"{CloudflareSignIn.AuthorizeAddress}?hostname={Uri.EscapeDataString(hostname)}&state={state}");
    }

    private async Task CallbackAsync(HttpContext context)
    {
        var request = context.Request;
        Isolate(context.Response.Headers);

        if (HttpMethods.IsPost(request.Method) is false || request.QueryString.HasValue || IsLinkHost(request) is false
            || System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(request.ContentType, out var type) is false
            || string.Equals(type.MediaType, "application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) is false
            || request.ContentLength > MaxCallbackBytes)
        {
            await RefuseAsync(context, StatusCodes.Status400BadRequest, "the callback isn't a form posted to the link");
            return;
        }

        var body = new byte[MaxCallbackBytes + 1];
        var read = 0;

        while (read < body.Length && await request.Body.ReadAsync(body.AsMemory(read), context.RequestAborted) is var count and > 0)
        {
            read += count;
        }

        var form = read > MaxCallbackBytes ? null : QueryHelpers.ParseQuery(Encoding.UTF8.GetString(body, 0, read));

        if (form is not { Count: 2 } || form.TryGetValue("state", out var states) is false || form.TryGetValue("assertion", out var assertions) is false
            || states is not [{ Length: > 0 } state] || assertions is not [{ Length: > 0 } assertion] || CloudflareSignIn.IsState(state) is false)
        {
            await RefuseAsync(context, StatusCodes.Status400BadRequest, "the callback's form is malformed");
            return;
        }

        var stateCookies = Cookies(request).Where(c => c.Name == StateCookiePrefix + state).ToList();
        var started = stateCookies is [var stateCookie] ? Unseal(stateKey, stateCookie.Value) : null;

        if (started is null || started.Length <= 8 + state.Length || Encoding.ASCII.GetString(started, 8, state.Length) != state || time.GetUtcNow() >= Expiry(started))
        {
            await RefuseAsync(context, StatusCodes.Status400BadRequest, "the browser didn't start this sign-in, or started it over 10 minutes ago");
            return;
        }

        var returnPath = Encoding.UTF8.GetString(started, 8 + state.Length, started.Length - 8 - state.Length);
        context.Response.Cookies.Delete(StateCookiePrefix + state, new CookieOptions { Path = CallbackPath, Secure = true, HttpOnly = true, SameSite = SameSiteMode.None });

        try
        {
            var visitor = await signIn.VerifyAsync(assertion, hostname, state, context.RequestAborted);

            if (emails.Contains(visitor.Email) is false && domains.Contains(visitor.Domain) is false)
                throw new SignInRefusedException("--allowed-mail doesn't name the address it vouches for");
        }
        catch (SignInRefusedException exp)
        {
            await RefuseAsync(context, StatusCodes.Status403Forbidden, $"Cloudflare's sign-in wasn't let in: {exp.Message}");
            return;
        }

        var expires = time.GetUtcNow() + SessionLength;
        context.Response.Cookies.Append(SessionCookie, Seal(sessionKey, [.. Seconds(expires), .. RandomNumberGenerator.GetBytes(NonceSize)]), new CookieOptions { Path = "/", Expires = expires, Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax });
        context.Response.StatusCode = StatusCodes.Status303SeeOther;
        context.Response.Headers.Location = returnPath;
    }

    private Task RefuseAsync(HttpContext context, int status, string why)
    {
        log($"bit share: refused a sign-in: {why}");
        context.Response.StatusCode = status;

        return context.Response.WriteAsync(status is StatusCodes.Status403Forbidden
            ? "This link isn't open to that email address. Open the link again and sign in with the address it was sent to, or ask whoever sent it."
            : "This sign-in took too long or didn't start here. Open the link again to sign in.");
    }

    private async Task ForwardAsync(HttpContext context)
    {
        // The shared address can't set the gate's cookies, nor have a response cached past it, other than in the visitor's own browser
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.SetCookie = context.Response.Headers.SetCookie.Where(c => IsGateCookie(CookieName(c)) is false).ToArray();
            context.Response.Headers.CacheControl = InTheBrowserAlone(context.Response.Headers.CacheControl.ToString());
            return Task.CompletedTask;
        });

        var error = await forwarder.SendAsync(context, destination, origin, Forwarding, GateTransformer.Instance);

        if (error is not ForwarderError.None && context.Response.HasStarted is false)
        {
            await context.Response.WriteAsync("The app behind this link isn't answering. Try again once it runs, or ask whoever sent you the link.");
        }
    }

    private bool HasSession(HttpRequest request)
    {
        var sessions = Cookies(request).Where(c => c.Name == SessionCookie).ToList();

        return sessions is [var session] && Unseal(sessionKey, session.Value) is { Length: 8 + NonceSize } payload && time.GetUtcNow() < Expiry(payload);
    }

    private bool IsLinkHost(HttpRequest request) => string.Equals(request.Host.Host, hostname, StringComparison.OrdinalIgnoreCase) && request.Host.Port is null or 443;

    /// <summary>Where the sign-in comes back to: the address asked for, on the link, never another site's.</summary>
    private static string? ReturnPath(HttpContext context)
    {
        var raw = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
        var path = context.Request.Path.Value ?? "";

        if (raw is null || raw.StartsWith('/') is false || raw.StartsWith("//", StringComparison.Ordinal) || raw.Contains('#') || raw.Contains('\\'))
            return null;

        return path.StartsWith("//", StringComparison.Ordinal) || path.Contains('\\') || path == CallbackPath ? null : raw;
    }

    private static string InTheBrowserAlone(string cacheControl)
    {
        if (Microsoft.Net.Http.Headers.CacheControlHeaderValue.TryParse(cacheControl, out var allowed) is false)
            return NotCached;

        allowed.Public = false;
        allowed.Private = true;
        allowed.PrivateHeaders.Clear();
        allowed.SharedMaxAge = null;

        return allowed.ToString();
    }

    private static void Isolate(IHeaderDictionary headers)
    {
        headers.CacheControl = NotCached;
        headers["Referrer-Policy"] = "no-referrer";
    }

    private static bool IsGateCookie(string name) => name == SessionCookie || name.StartsWith(StateCookiePrefix, StringComparison.Ordinal);

    private static string CookieName(string? cookie) => (cookie ?? "").Split(';', 2)[0].Split('=', 2)[0].Trim();

    private static IEnumerable<(string Name, string Value, string Raw)> Cookies(HttpRequest request) => request.Headers.Cookie
        .SelectMany(header => (header ?? "").Split(';'))
        .Select(pair => pair.Trim())
        .Where(pair => pair.Length > 0)
        .Select(pair =>
        {
            var parts = pair.Split('=', 2);
            return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "", pair);
        });

    private static byte[] Seconds(DateTimeOffset moment)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(bytes, moment.ToUnixTimeSeconds());
        return bytes;
    }

    private static DateTimeOffset Expiry(byte[] payload) => DateTimeOffset.FromUnixTimeSeconds(BinaryPrimitives.ReadInt64BigEndian(payload));

    private static string Seal(byte[] key, byte[] payload) => $"{Base64Url.EncodeToString(payload)}.{Base64Url.EncodeToString(HMACSHA256.HashData(key, payload))}";

    private static byte[]? Unseal(byte[] key, string value)
    {
        var parts = value.Split('.');

        if (parts.Length != 2)
            return null;

        try
        {
            var payload = Base64Url.DecodeFromChars(parts[0]);
            return CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(key, payload), Base64Url.DecodeFromChars(parts[1])) ? payload : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Forwards the request as cloudflared sent it, its Host and X-Forwarded headers included, without the gate's cookies.</summary>
    private sealed class GateTransformer : HttpTransformer
    {
        public static readonly GateTransformer Instance = new();

        public override async ValueTask TransformRequestAsync(HttpContext httpContext, HttpRequestMessage proxyRequest, string destinationPrefix, CancellationToken cancellationToken)
        {
            await base.TransformRequestAsync(httpContext, proxyRequest, destinationPrefix, cancellationToken);

            var kept = Cookies(httpContext.Request).Where(c => IsGateCookie(c.Name) is false).Select(c => c.Raw).ToList();
            proxyRequest.Headers.Remove("Cookie");

            if (kept.Count > 0)
            {
                proxyRequest.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", kept));
            }
        }
    }
}
