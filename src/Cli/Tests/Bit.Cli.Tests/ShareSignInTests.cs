using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Bit.Cli.Sharing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Bit.Cli.Tests;

/// <summary>
/// The link of bit share --allowed-mail, which reaches the shared address only through <see cref="SignInGate"/>: Cloudflare's
/// sign-in for quick tunnels and what it posts back are played by a key of the test's own, published the way Cloudflare
/// publishes its keys.
/// </summary>
[TestClass]
public class ShareSignInTests
{
    private const string Hostname = "calm-river-forty-two.trycloudflare.com";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AVisitorWithoutASession_Should_BeSentToCloudflaresSignIn()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);

        using var response = await test.SendAsync(HttpMethod.Get, "/boards?tab=2");

        Assert.AreEqual(HttpStatusCode.Found, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.AreEqual(CloudflareSignIn.AuthorizeAddress, location.GetLeftPart(UriPartial.Path));
        StringAssert.StartsWith(location.Query, $"?hostname={Hostname}&state=");
        var state = location.Query[$"?hostname={Hostname}&state=".Length..];
        Assert.IsTrue(CloudflareSignIn.IsState(state), state);

        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        StringAssert.StartsWith(cookie, (SignInGate.StateCookiePrefix + state + "=").ToLowerInvariant());
        StringAssert.Contains(cookie, $"path={SignInGate.CallbackPath}");
        StringAssert.Contains(cookie, "samesite=none");
        StringAssert.Contains(cookie, "secure");
        StringAssert.Contains(cookie, "httponly");
        Assert.IsTrue(response.Headers.CacheControl is { Private: true, NoStore: true }, response.Headers.CacheControl?.ToString());

        using var post = await test.SendAsync(HttpMethod.Post, "/api/comments");
        Assert.AreEqual(HttpStatusCode.Unauthorized, post.StatusCode);

        using var elsewhere = await test.SendAsync(HttpMethod.Get, "/boards", host: "127.0.0.1");
        Assert.AreEqual(HttpStatusCode.BadRequest, elsewhere.StatusCode, "Only the link's own name starts a sign-in.");

        Assert.IsEmpty(test.Origin.Requests, "Nothing reaches the shared address before a sign-in.");
    }

    [TestMethod]
    public async Task AnAllowedVisitor_Should_StaySignedInForFourHoursThoughCloudflareSaysTheSignInExpiresInSeconds()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);

        using var signedIn = await test.SignInAsync("/boards/payments?tab=2", claims => claims["email"] = "Alice@Example.com");

        Assert.AreEqual(HttpStatusCode.SeeOther, signedIn.StatusCode);
        Assert.AreEqual("/boards/payments?tab=2", signedIn.Headers.Location?.OriginalString);
        var session = test.SessionCookie(signedIn);
        var setCookie = signedIn.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(SignInGate.SessionCookie, StringComparison.Ordinal)).ToLowerInvariant();
        StringAssert.Contains(setCookie, "path=/");
        StringAssert.Contains(setCookie, "samesite=lax");
        StringAssert.Contains(setCookie, "secure");
        StringAssert.Contains(setCookie, "httponly");
        StringAssert.Contains(setCookie, $"expires={test.Clock.Now.AddHours(4):R}".ToLowerInvariant());

        foreach (var later in new[] { TimeSpan.FromMinutes(1), TimeSpan.FromHours(3) })
        {
            test.Clock.Now += later;

            using var page = await test.SendAsync(HttpMethod.Get, "/boards/payments", cookies: $"theme=dark; {session}; lang=fa");
            Assert.AreEqual(HttpStatusCode.OK, page.StatusCode);
            Assert.AreEqual("origin", await page.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        var reached = test.Origin.Requests.Last();
        Assert.AreEqual("/boards/payments", reached.Target);
        Assert.AreEqual(Hostname, reached.Host, "The shared address gets the link's name, as cloudflared gives it.");
        Assert.AreEqual("theme=dark; lang=fa", reached.Cookie, "The shared address never gets the gate's cookie.");

        using var post = await test.SendAsync(HttpMethod.Post, "/api/comments", cookies: session);
        Assert.AreEqual(HttpStatusCode.OK, post.StatusCode);

        test.Clock.Now += TimeSpan.FromHours(1);

        using var expired = await test.SendAsync(HttpMethod.Get, "/boards/payments", cookies: session);
        Assert.AreEqual(HttpStatusCode.Found, expired.StatusCode, "Four hours after the sign-in, the visitor signs in again.");
    }

    [TestMethod]
    public async Task AnAddressOfAnAllowedDomain_Should_BeLetIn()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com", "*@contoso.com"]);

        using var signedIn = await test.SignInAsync("/", claims => claims["email"] = "bob@contoso.com");

        Assert.AreEqual(HttpStatusCode.SeeOther, signedIn.StatusCode);
    }

    [TestMethod]
    [DataRow("an address --allowed-mail doesn't name")]
    [DataRow("a subdomain of an allowed domain")]
    [DataRow("signed with a key Cloudflare doesn't publish")]
    [DataRow("signed with another algorithm")]
    [DataRow("made for another link")]
    [DataRow("made for another sign-in")]
    [DataRow("issued by someone else")]
    [DataRow("meant for someone else")]
    [DataRow("of another type")]
    [DataRow("expired")]
    [DataRow("valid for over two minutes")]
    [DataRow("without the sign-in's expiry")]
    [DataRow("outliving the sign-in")]
    [DataRow("tampered with")]
    public async Task ASignIn_Should_BeRefusedUnlessCloudflareMadeItForThisLinkAndAnAllowedAddress(string signIn)
    {
        await using var test = await GateTest.StartAsync(["alice@example.com", "*@contoso.com"]);
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        using var refused = await test.SignInAsync("/", claims =>
        {
            var now = test.Clock.Now.ToUnixTimeSeconds();

            switch (signIn)
            {
                case "an address --allowed-mail doesn't name": claims["email"] = "mallory@example.com"; break;
                case "a subdomain of an allowed domain": claims["email"] = "mallory@evil.contoso.com"; break;
                case "made for another link": claims["callback_host"] = "other-link-name-here.trycloudflare.com"; break;
                case "made for another sign-in": claims["state"] = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)); break;
                case "issued by someone else": claims["iss"] = "https://login.example.com"; break;
                case "meant for someone else": claims["aud"] = new JsonArray("someone-else"); break;
                case "of another type": claims["type"] = "access"; break;
                case "expired": claims["iat"] = now - 60; claims["exp"] = now - 1; break;
                case "valid for over two minutes": claims["exp"] = now + 180; claims["identity_exp"] = now + 180; break;
                case "without the sign-in's expiry": claims.Remove("identity_exp"); break;
                case "outliving the sign-in": claims["identity_exp"] = now + 2; break;
            }
        }, sign: signIn switch
        {
            "signed with a key Cloudflare doesn't publish" => (header, claims) => Broker.Sign(otherKey, header, claims),
            "signed with another algorithm" => (header, claims) => Broker.Sign(test.Broker.Key, WithAlgorithm(header, "ES384"), claims),
            "tampered with" => (header, claims) => Tamper(Broker.Sign(test.Broker.Key, header, claims)),
            _ => null
        });

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode, signIn);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(TestContext.CancellationToken), "Open the link again", signIn);
        Assert.IsFalse(refused.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith(SignInGate.SessionCookie, StringComparison.Ordinal)), signIn);
        Assert.IsEmpty(test.Origin.Requests, signIn);
    }

    [TestMethod]
    public async Task ASignInTheBrowserDidntStart_Should_BeRefused()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);
        var state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var assertion = test.Broker.Assertion(test.Clock.Now, state);

        using var withoutCookie = await test.CallbackAsync(state, assertion, cookies: null);
        using var forgedCookie = await test.CallbackAsync(state, assertion, cookies: $"{SignInGate.StateCookiePrefix}{state}=e30.e30");

        Assert.AreEqual(HttpStatusCode.BadRequest, withoutCookie.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, forgedCookie.StatusCode);

        using var started = await test.SendAsync(HttpMethod.Get, "/");
        var startedState = started.Headers.Location!.Query.Split("state=")[1];
        var stateCookie = started.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        test.Clock.Now += TimeSpan.FromMinutes(11);

        using var late = await test.CallbackAsync(startedState, test.Broker.Assertion(test.Clock.Now, startedState), stateCookie);
        Assert.AreEqual(HttpStatusCode.BadRequest, late.StatusCode, "A sign-in started over 10 minutes ago isn't let in.");
        StringAssert.Contains(await late.Content.ReadAsStringAsync(TestContext.CancellationToken), "Open the link again");
    }

    [TestMethod]
    public async Task AForgedSession_Should_NotReachTheSharedAddress()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);
        await using var other = await GateTest.StartAsync(["alice@example.com"]);
        using var signedInElsewhere = await other.SignInAsync("/");

        foreach (var session in new[] { $"{SignInGate.SessionCookie}=e30.e30", other.SessionCookie(signedInElsewhere), $"{SignInGate.SessionCookie}=nonsense" })
        {
            using var response = await test.SendAsync(HttpMethod.Get, "/", cookies: session);
            Assert.AreEqual(HttpStatusCode.Found, response.StatusCode, session);
        }

        Assert.IsEmpty(test.Origin.Requests);
    }

    [TestMethod]
    public async Task TheSharedAddress_Should_NeitherSetTheGatesCookiesNorHaveItsAnswersCachedOutsideTheVisitorsBrowser()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);
        using var signedIn = await test.SignInAsync("/");

        using var response = await test.SendAsync(HttpMethod.Get, "/sets-cookies", cookies: test.SessionCookie(signedIn));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        CollectionAssert.AreEqual(new[] { "kept=1; path=/" }, response.Headers.GetValues("Set-Cookie").ToArray());
        Assert.IsTrue(response.Headers.CacheControl is { Private: true, NoStore: false, Public: false, SharedMaxAge: null, MaxAge: { Days: 365 } }, $"Only the visitor's own browser keeps what the shared address lets it keep: {response.Headers.CacheControl}");

        using var silent = await test.SendAsync(HttpMethod.Get, "/", cookies: test.SessionCookie(signedIn));
        Assert.IsTrue(silent.Headers.CacheControl is { Private: true, NoStore: true }, silent.Headers.CacheControl?.ToString());
        Assert.AreEqual("same-origin", response.Headers.GetValues("Referrer-Policy").Single(), "The shared address's own policy stays.");
    }

    [TestMethod]
    public async Task ASharedAddressThatIsDown_Should_GiveTheVisitorASentence()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);
        using var signedIn = await test.SignInAsync("/");
        await test.Origin.DisposeAsync();

        using var response = await test.SendAsync(HttpMethod.Get, "/boards", cookies: test.SessionCookie(signedIn));

        Assert.AreEqual(HttpStatusCode.BadGateway, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(TestContext.CancellationToken), "isn't answering");
    }

    [TestMethod]
    public async Task AWebSocket_Should_ReachTheSharedAddressOnlyWithASession()
    {
        await using var test = await GateTest.StartAsync(["alice@example.com"]);
        using var signedIn = await test.SignInAsync("/");
        var address = new Uri($"ws://{test.Gate.Address.Authority}/ws");

        using var refused = new ClientWebSocket();
        await Assert.ThrowsExactlyAsync<WebSocketException>(() => refused.ConnectAsync(address, TestContext.CancellationToken));

        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Cookie", test.SessionCookie(signedIn));
        await socket.ConnectAsync(address, TestContext.CancellationToken);
        await socket.SendAsync("ping"u8.ToArray(), WebSocketMessageType.Text, true, TestContext.CancellationToken);

        var buffer = new byte[16];
        var received = await socket.ReceiveAsync(buffer, TestContext.CancellationToken);
        Assert.AreEqual("ping", Encoding.UTF8.GetString(buffer, 0, received.Count));
    }

    [TestMethod]
    public void CloudflaresKeys_Should_BeRefusedWholeWhenOneIsntAnEs256PublicKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var good = Broker.Jwk(key, "good");
        var withPrivatePart = Broker.Jwk(key, "private");
        withPrivatePart["d"] = Base64Url.EncodeToString(key.ExportParameters(true).D!);

        Assert.HasCount(1, CloudflareSignIn.ParseKeys(Encoding.UTF8.GetBytes(new JsonObject { ["keys"] = new JsonArray(good.DeepClone()) }.ToJsonString())));

        foreach (var bad in new JsonNode[] { withPrivatePart, Change(good, "alg", "RS256"), Change(good, "use", "enc"), Change(good, "crv", "P-384") })
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => CloudflareSignIn.ParseKeys(Encoding.UTF8.GetBytes(new JsonObject { ["keys"] = new JsonArray(good.DeepClone(), bad.DeepClone()) }.ToJsonString())), bad.ToJsonString());
        }
    }

    private static JsonObject Change(JsonObject key, string name, string value)
    {
        var changed = (JsonObject)key.DeepClone();
        changed["kid"] = "changed-" + name;
        changed[name] = value;
        return changed;
    }

    private static JsonObject WithAlgorithm(JsonObject header, string algorithm)
    {
        header["alg"] = algorithm;
        return header;
    }

    private static string Tamper(string token)
    {
        var parts = token.Split('.');
        var claims = JsonNode.Parse(Base64Url.DecodeFromChars(parts[1]))!;
        claims["email"] = "mallory@example.com";
        return $"{parts[0]}.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(claims.ToJsonString()))}.{parts[2]}";
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Cloudflare's sign-in for quick tunnels, as far as the gate sees it: a key it publishes, and the tokens it signs with it.</summary>
    public sealed class Broker : HttpMessageHandler
    {
        public ECDsa Key { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public int KeyRequests { get; private set; }

        public static JsonObject Jwk(ECDsa key, string keyId)
        {
            var point = key.ExportParameters(false).Q;
            return new JsonObject { ["kty"] = "EC", ["crv"] = "P-256", ["x"] = Base64Url.EncodeToString(point.X), ["y"] = Base64Url.EncodeToString(point.Y), ["alg"] = "ES256", ["use"] = "sig", ["kid"] = keyId };
        }

        public static string Sign(ECDsa key, JsonObject header, JsonObject claims)
        {
            var signed = $"{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(header.ToJsonString()))}.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(claims.ToJsonString()))}";
            return $"{signed}.{Base64Url.EncodeToString(key.SignData(Encoding.ASCII.GetBytes(signed), HashAlgorithmName.SHA256))}";
        }

        public static JsonObject Header() => new() { ["alg"] = "ES256", ["kid"] = "broker-key-2026-09-29", ["typ"] = "JWT" };

        /// <summary>What Cloudflare's sign-in posts back today: the visitor's sign-in expires five seconds after it.</summary>
        public static JsonObject Claims(DateTimeOffset now, string state) => new()
        {
            ["iss"] = CloudflareSignIn.Issuer,
            ["aud"] = new JsonArray(CloudflareSignIn.Audience),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.ToUnixTimeSeconds() + 5,
            ["type"] = CloudflareSignIn.AssertionType,
            ["email"] = "alice@example.com",
            ["callback_host"] = Hostname,
            ["state"] = state,
            ["identity_exp"] = now.ToUnixTimeSeconds() + 5
        };

        public string Assertion(DateTimeOffset now, string state) => Sign(Key, Header(), Claims(now, state));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(CloudflareSignIn.KeysAddress, request.RequestUri?.ToString());
            KeyRequests++;
            var keys = new JsonObject { ["keys"] = new JsonArray(Jwk(Key, "broker-key-2026-09-29")) };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(keys.ToJsonString()) });
        }
    }

    /// <summary>The shared address: it answers every request, echoes a WebSocket's messages and sets cookies when asked to.</summary>
    private sealed class Origin : IAsyncDisposable
    {
        private readonly WebApplication app;

        private Origin(WebApplication app) => this.app = app;

        public ConcurrentQueue<(string Method, string Target, string Host, string? Cookie)> Requests { get; } = [];

        public Uri Address => new(app.Urls.First());

        public static async Task<Origin> StartAsync()
        {
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
            var app = builder.Build();
            var origin = new Origin(app);

            app.UseWebSockets();
            app.Run(async context =>
            {
                origin.Requests.Enqueue((context.Request.Method, context.Request.Path + context.Request.QueryString, context.Request.Host.Value!, context.Request.Headers.Cookie.ToString() is { Length: > 0 } cookie ? cookie : null));

                if (context.WebSockets.IsWebSocketRequest)
                {
                    using var socket = await context.WebSockets.AcceptWebSocketAsync();
                    var buffer = new byte[16];
                    var received = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    await socket.SendAsync(buffer.AsMemory(0, received.Count), WebSocketMessageType.Text, true, CancellationToken.None);
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }

                if (context.Request.Path == "/sets-cookies")
                {
                    context.Response.Headers.Append("Set-Cookie", $"{SignInGate.SessionCookie}=planted; path=/");
                    context.Response.Headers.Append("Set-Cookie", "kept=1; path=/");
                    context.Response.Headers.CacheControl = "public, max-age=31536000, s-maxage=600, immutable";
                    context.Response.Headers["Referrer-Policy"] = "same-origin";
                }

                await context.Response.WriteAsync("origin");
            });

            await app.StartAsync();
            return origin;
        }

        public async ValueTask DisposeAsync() => await app.DisposeAsync();
    }

    private sealed class GateTest : IAsyncDisposable
    {
        private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false });

        private GateTest(Origin origin, SignInGate gate, Broker broker, Clock clock)
        {
            Origin = origin;
            Gate = gate;
            Broker = broker;
            Clock = clock;
        }

        public Origin Origin { get; }

        public SignInGate Gate { get; }

        public Broker Broker { get; }

        public Clock Clock { get; }

        public static async Task<GateTest> StartAsync(string[] allowedMail)
        {
            var origin = await Origin.StartAsync();
            var broker = new Broker();
            var clock = new Clock();
            var gate = await SignInGate.StartAsync(origin.Address, Hostname, allowedMail, new CloudflareSignIn(broker, clock), clock, _ => { }, CancellationToken.None);
            return new GateTest(origin, gate, broker, clock);
        }

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string target, string? cookies = null, string host = Hostname, HttpContent? content = null)
        {
            using var request = new HttpRequestMessage(method, new Uri(Gate.Address, target)) { Content = content };
            request.Headers.Host = host;

            if (cookies is not null)
            {
                request.Headers.Add("Cookie", cookies);
            }

            return await client.SendAsync(request);
        }

        public Task<HttpResponseMessage> CallbackAsync(string state, string assertion, string? cookies)
            => SendAsync(HttpMethod.Post, SignInGate.CallbackPath, cookies, content: new FormUrlEncodedContent(new Dictionary<string, string> { ["state"] = state, ["assertion"] = assertion }));

        /// <summary>Opens <paramref name="target"/> without a session and signs in the way Cloudflare's sign-in posts back.</summary>
        public async Task<HttpResponseMessage> SignInAsync(string target, Action<JsonObject>? change = null, Func<JsonObject, JsonObject, string>? sign = null)
        {
            using var started = await SendAsync(HttpMethod.Get, target);
            Assert.AreEqual(HttpStatusCode.Found, started.StatusCode);

            var state = started.Headers.Location!.Query.Split("state=")[1];
            var stateCookie = started.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
            var claims = Broker.Claims(Clock.Now, state);
            change?.Invoke(claims);

            return await CallbackAsync(state, sign?.Invoke(Broker.Header(), claims) ?? Broker.Sign(Broker.Key, Broker.Header(), claims), stateCookie);
        }

        public string SessionCookie(HttpResponseMessage signedIn) => signedIn.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(SignInGate.SessionCookie + "=", StringComparison.Ordinal)).Split(';')[0];

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await Gate.DisposeAsync();
            await Origin.DisposeAsync();
            Broker.Dispose();
        }
    }
}
