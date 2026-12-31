//+:cnd:noEmit
using System.Text;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;
using Boilerplate.Server.Shared.Infrastructure.HealthChecks;
//#if (signalR == true)
using Microsoft.AspNetCore.SignalR;
using Boilerplate.Server.Api.Infrastructure.SignalR;
//#endif
//#if (notification == true)
using AdsPush;
using AdsPush.Abstraction;
using Boilerplate.Server.Api.Features.PushNotification;
//#endif

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class EachHealthCheckJudgesItsServiceTests
{
    public TestContext TestContext { get; set; } = default!;

    private const string Spf = "v=spf1 include:_spf.google.com ~all";
    private const string Dmarc = "v=DMARC1; p=quarantine; rua=mailto:dmarc@example.com";

    /// <summary>
    /// The checks whose judgement is the app's own, each against the answers its service really gives, without a server:
    /// a check that calls a broken setup healthy hides the reason sign-in codes or pushes stopped arriving, and one that calls
    /// a working setup unhealthy cries wolf until nobody reads the report.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task EachHealthCheckJudgesItsService()
    {
        // The signing certificate warns before it expires and sign-in breaks.
        var now = DateTimeOffset.UtcNow;
        foreach (var (notBeforeDays, notAfterDays, expected) in new[] { (-10, 90, HealthStatus.Healthy), (-10, 10, HealthStatus.Degraded), (-10, -1, HealthStatus.Unhealthy), (1, 90, HealthStatus.Unhealthy) })
        {
            using var rsa = RSA.Create(2048);
            using var certificate = new CertificateRequest("CN=AppCertificate", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(now.AddDays(notBeforeDays), now.AddDays(notAfterDays));

            Assert.AreEqual(expected, AppCertificateHealthCheck.Check(certificate, now).Status, $"A certificate valid from {notBeforeDays} to {notAfterDays} days from now.");
        }

        // A wrong SMTP password is reported, so sign-in codes don't stop going out unnoticed.
        foreach (var (userName, password, expected) in new[] { ("user", "secret", HealthStatus.Healthy), ("user", "wrong", HealthStatus.Degraded), ("", "", HealthStatus.Healthy) })
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            var smtpServer = RunFakeSmtpServer(listener, TestContext.CancellationToken);

            var result = await Check(new SmtpHealthCheck(new SmtpSettings("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, userName, password, EnableSsl: false)));

            Assert.AreEqual(expected, result.Status, $"SMTP sign-in as '{userName}' with '{password}': {result.Exception?.Message}");
            await smtpServer;
        }

        // A domain whose mail lands in spam, sign-in codes included, is flagged, with no false alarm where mail is caught or the
        // organizational domain's DMARC covers a subdomain.
        foreach (var (domain, records, expected, why) in new (string, Dictionary<string, string[]>, HealthStatus, string)[]
        {
            ("example.com", new() { ["example.com"] = ["google-site-verification=abc", Spf], ["_dmarc.example.com"] = [Dmarc] }, HealthStatus.Healthy, "SPF and DMARC"),
            ("example.com", new() { ["example.com"] = ["google-site-verification=abc"], ["_dmarc.example.com"] = [Dmarc] }, HealthStatus.Degraded, "no SPF"),
            ("example.com", new() { ["example.com"] = ["v=spf1 +all"], ["_dmarc.example.com"] = [Dmarc] }, HealthStatus.Degraded, "an SPF that lets every server send"),
            ("example.com", new() { ["example.com"] = [Spf, "v=spf1 include:sendgrid.net ~all"], ["_dmarc.example.com"] = [Dmarc] }, HealthStatus.Degraded, "two SPF records, which receivers treat as none"),
            ("example.com", new() { ["example.com"] = [Spf] }, HealthStatus.Degraded, "no DMARC"),
            ("example.com", new() { ["example.com"] = [Spf], ["_dmarc.example.com"] = ["v=DMARC1"] }, HealthStatus.Degraded, "a DMARC without a policy"),
            ("example.com", new() { ["example.com"] = [Spf], ["_dmarc.example.com"] = ["v=DMARC1; p=quarantine", "v=DMARC1; p=reject"] }, HealthStatus.Degraded, "two DMARC records, which receivers ignore"),
            ("example.com", new() { ["example.com"] = [Spf], ["_dmarc.example.com"] = ["v=DMARC1; rua=mailto:dmarc@example.com"] }, HealthStatus.Healthy, "a DMARC with a reporting address, which is p=none"),
            ("mail.example.com", new() { ["mail.example.com"] = [Spf], ["_dmarc.example.com"] = [Dmarc] }, HealthStatus.Healthy, "a subdomain under its organization's DMARC"),
        })
        {
            var result = await Check(new EmailDeliveryHealthCheck(new(domain, "smtp.example.net", AppleSignIn: false), (name, _) => Task.FromResult(records.GetValueOrDefault(name) ?? [])));

            Assert.AreEqual(expected, result.Status, $"{domain} with {why}: {result.Description}");
        }

        var dnsDown = await Check(new EmailDeliveryHealthCheck(new("example.com", "smtp.example.net", AppleSignIn: false), (_, _) => Task.FromException<string[]>(new InvalidOperationException("SERVFAIL"))));
        Assert.AreEqual(HealthStatus.Degraded, dnsDown.Status, "A DNS outage fails /health.");

        foreach (var (smtpHost, isDevelopment) in new[] { ("smtp.ethereal.email", false), ("localhost", true), ("127.0.0.1", true) })
        {
            Assert.IsNull(EmailDeliverySettings.For("DoNotReply@example.com", smtpHost, appleSignIn: false, isDevelopment), $"Mail caught by {smtpHost} is checked for deliverability.");
        }

        Assert.IsNotNull(EmailDeliverySettings.For("DoNotReply@Example.COM", "smtp.example.net", appleSignIn: false, isDevelopment: false), "Mail a deployment really delivers goes unchecked.");

        // Each website the project lists is watched once, past a CDN's cache, and a site that is down says why.
        var websites = WebsiteHealthCheck.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Websites"] = "example.com, https://EXAMPLE.com/ https://example.com/A https://example.com/a",
            ["Websites:0"] = "http://example.com"
        }).Build().GetSection("Websites"));

        Assert.HasCount(4, websites, $"A site listed twice is checked twice, or two pages are taken for one: {string.Join(", ", websites)}");

        var sitesBuilder = WebApplication.CreateSlimBuilder();
        //#if (signalR == true)
        sitesBuilder.Services.AddSignalR();
        //#endif
        await using var sites = sitesBuilder.Build();
        sites.Urls.Add("http://127.0.0.1:0");
        HashSet<string?> cacheBusters = [];
        // Behind a CDN only a request it hasn't seen reaches the site, so a site that went down would look up.
        sites.MapGet("/up", (string v) => cacheBusters.Add(v) ? Results.Ok("up") : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
        sites.MapGet("/down", () => Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
        sites.MapGet("/moved", () => Results.Redirect("/gone"));
        //#if (signalR == true)
        // A CDN or a proxy that refuses WebSockets, and a hub that doesn't answer one, are reported with the reason.
        sites.UseWebSockets();
        sites.MapHub<PlainHub>("/app-hub");
        sites.MapGet("/refuses/app-hub", () => Results.StatusCode(StatusCodes.Status403Forbidden));
        sites.MapGet("/challenges/app-hub", (HttpContext context) =>
        {
            context.Response.Headers["cf-mitigated"] = "challenge";
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        });
        sites.MapGet("/closes/app-hub", async (HttpContext context) =>
        {
            using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
            await webSocket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, null, context.RequestAborted);
        });
        //#endif
        await sites.StartAsync(TestContext.CancellationToken);
        var origin = sites.Urls.Single().TrimEnd('/');

        var httpClientFactory = new PlainHttpClientFactory();

        Assert.AreEqual(HealthStatus.Healthy, (await Check(new WebsiteHealthCheck(httpClientFactory, $"{origin}/up", bypassCache: true))).Status);
        Assert.AreEqual(HealthStatus.Healthy, (await Check(new WebsiteHealthCheck(httpClientFactory, $"{origin}/up", bypassCache: true))).Status, "The second check is answered from the cache.");

        foreach (var site in new[] { $"{origin}/down", $"{origin}/moved", $"http://127.0.0.1:{ClosedPort()}", "ftp://files.example.com" })
        {
            var result = await Check(new WebsiteHealthCheck(httpClientFactory, site, bypassCache: true));

            Assert.AreEqual(HealthStatus.Degraded, result.Status, $"{site} isn't up, yet it reports {result.Status}.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(result.Description), $"{site} is down and the report doesn't say why.");
        }

        //#if (signalR == true)
        Assert.AreEqual(HealthStatus.Healthy, (await Check(new AppHubHealthCheck(origin))).Status, "The hub answers, yet its check fails.");

        foreach (var (address, reason) in new[]
        {
            ($"{origin}/refuses", "403"), ($"{origin}/challenges", "Cloudflare"), ($"{origin}/closes", "didn't accept"),
            ($"http://127.0.0.1:{ClosedPort()}", "connection failed"), ("https://api.invalid", "resolve"), ("ftp://api.example.com", "not an http")
        })
        {
            var result = await Check(new AppHubHealthCheck(address));

            Assert.AreEqual(HealthStatus.Degraded, result.Status, $"{address} has no hub to connect to, yet it reports {result.Status}.");
            Assert.Contains(reason, result.Description!, $"{address} doesn't say why.");
        }
        //#endif

        // A monitor's probes, and probes arriving together, cost the paid or rate-limited service one call; a failing result is
        // never reused, so a recovery shows on the next probe.
        var timeProvider = new ManualTimeProvider();
        var innerCheck = new CountingHealthCheck();
        var cachedCheck = new CachedHealthCheck(() => innerCheck, new(), timeProvider, cacheDuration: TimeSpan.FromMinutes(5));

        await Check(cachedCheck);
        timeProvider.Now += TimeSpan.FromMinutes(4);
        await Check(cachedCheck);
        Assert.AreEqual(1, innerCheck.Calls, "A recent healthy result is paid for again.");

        timeProvider.Now += TimeSpan.FromMinutes(2);
        await Check(cachedCheck);
        Assert.AreEqual(2, innerCheck.Calls, "An old healthy result is reused forever.");

        innerCheck.NextResult = HealthCheckResult.Degraded("Down");
        timeProvider.Now += TimeSpan.FromMinutes(6);
        await Check(cachedCheck);
        await Check(cachedCheck);
        Assert.AreEqual(4, innerCheck.Calls, "A failing result is reused, so a recovery stays hidden.");

        var gate = new TaskCompletionSource();
        innerCheck.Gate = gate.Task;
        var probes = Enumerable.Range(0, 5).Select(_ => Check(cachedCheck)).ToArray();
        gate.SetResult();
        await Task.WhenAll(probes);
        Assert.AreEqual(5, innerCheck.Calls, "Probes arriving together each make the call.");
        //#if (notification == true)

        // Wrong push credentials, or an app deployed on Apple's sandbox, are flagged; a working setup, whose provider only
        // rejects the probe's made-up device token, isn't.
        foreach (var (target, errorType, expected) in new[]
        {
            (AdsPushTarget.Ios, AdsPushErrorType.InvalidToken, HealthStatus.Healthy),
            (AdsPushTarget.Android, AdsPushErrorType.InvalidToken, HealthStatus.Healthy),
            (AdsPushTarget.Ios, AdsPushErrorType.InvalidAuthConfiguration, HealthStatus.Degraded),
            (AdsPushTarget.Android, AdsPushErrorType.InvalidAuthConfiguration, HealthStatus.Degraded),
        })
        {
            var adsPushSender = A.Fake<IAdsPushSender>();
            A.CallTo(() => adsPushSender.BasicSendAsync(target, A<string>._, A<AdsPushBasicSendPayload>._, A<CancellationToken>._))
                .ThrowsAsync(new AdsPushException(errorType.ToString(), errorType, null!));

            var result = await Check(new PushNotificationHealthCheck(adsPushSender, target, apnsSandboxOutsideDevelopment: false));

            Assert.AreEqual(expected, result.Status, $"{target} answering {errorType}: {result.Exception?.Message}");
        }

        var onTheSandbox = A.Fake<IAdsPushSender>();
        Assert.AreEqual(HealthStatus.Degraded, (await Check(new PushNotificationHealthCheck(onTheSandbox, AdsPushTarget.Ios, apnsSandboxOutsideDevelopment: true))).Status,
            "A deployed app on the APNs sandbox looks healthy while no TestFlight or App Store user gets a push.");
        //#endif

        // What a check reports it talks to keeps the host name and drops whatever secret its address carries.
        Assert.AreEqual("smtp.example.com", HealthCheckDependency.HostOf("smtp://user:password@smtp.example.com:587"));
        Assert.AreEqual("o1.ingest.sentry.io", HealthCheckDependency.HostOf("https://publickey@o1.ingest.sentry.io/42"));
        Assert.AreEqual("api.example.com", HealthCheckDependency.HostOf("api.example.com"));
        Assert.AreEqual("api.example.com", HealthCheckDependency.HostOf(new Uri("https://api.example.com/v1/?key=1")));
        Assert.IsNull(HealthCheckDependency.HostOf("Endpoint=https://x;AccessKey=secret"), "A connection string is taken for a host.");
    }

    private async Task<HealthCheckResult> Check(IHealthCheck healthCheck)
    {
        var registration = new HealthCheckRegistration("test", healthCheck, failureStatus: HealthStatus.Degraded, tags: null);

        return await healthCheck.CheckHealthAsync(new HealthCheckContext { Registration = registration }, TestContext.CancellationToken);
    }

    private static int ClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>
    /// Just enough SMTP for the check. Like Exchange Online, it only offers AUTH LOGIN; it accepts user / secret.
    /// </summary>
    private static async Task RunFakeSmtpServer(TcpListener listener, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };

        await writer.WriteLineAsync("220 fake.smtp ESMTP");

        while (await reader.ReadLineAsync(cancellationToken) is { } command)
        {
            if (command.StartsWith("EHLO ", StringComparison.Ordinal))
            {
                await writer.WriteLineAsync("250-fake.smtp");
                await writer.WriteLineAsync("250 AUTH LOGIN XOAUTH2");
            }
            else if (command is "AUTH LOGIN")
            {
                await writer.WriteLineAsync("334 VXNlcm5hbWU6");
                var userName = await reader.ReadLineAsync(cancellationToken);
                await writer.WriteLineAsync("334 UGFzc3dvcmQ6");
                var password = await reader.ReadLineAsync(cancellationToken);

                await writer.WriteLineAsync(userName == Convert.ToBase64String("user"u8) && password == Convert.ToBase64String("secret"u8)
                    ? "235 2.7.0 Authentication successful"
                    : "535 5.7.8 Authentication credentials invalid");
            }
            else if (command.StartsWith("AUTH ", StringComparison.Ordinal))
            {
                await writer.WriteLineAsync("504 5.7.4 Unrecognized authentication type");
            }
            else if (command is "QUIT")
            {
                await writer.WriteLineAsync("221 Bye");
                return;
            }
            else
            {
                await writer.WriteLineAsync("502 Command not implemented");
            }
        }
    }

    //#if (signalR == true)
    private sealed class PlainHub : Hub;
    //#endif

    private sealed class PlainHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CountingHealthCheck : IHealthCheck
    {
        public HealthCheckResult NextResult { get; set; } = HealthCheckResult.Healthy();

        public Task Gate { get; set; } = Task.CompletedTask;

        private int calls;
        public int Calls => calls;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref calls);
            await Gate;
            return NextResult;
        }
    }
}
