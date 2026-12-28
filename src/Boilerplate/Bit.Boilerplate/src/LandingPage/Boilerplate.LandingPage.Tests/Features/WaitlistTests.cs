using System.Reflection;
using FluentEmail.Core.Interfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Boilerplate.LandingPage.Client.Resources;
using Boilerplate.LandingPage.Server.Features.Waitlist;

namespace Boilerplate.LandingPage.Tests.Features;

[TestClass]
public class WaitlistTests
{
    private static readonly RecordingEmailSender emails = new();
    private static readonly TestClock clock = new(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));
    private static LandingTestServer server = default!;
    private static HttpClient client = default!;
    private static readonly Uri siteUrl = new("http://trusted.example/");
    private static int visitors;

    private static readonly LandingSite? site = LandingSites.All.FirstOrDefault(candidate => typeof(LandingSites).Assembly.GetTypes()
        .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
        .Any(route => route.Template == $"{candidate.Path}/waitlist/confirm"));

    [ClassInitialize]
    public static async Task Start(TestContext testContext)
    {
        if (site is null)
            return;

        server = await StartServer(emails);
        client = server.CreateClient();
    }

    [ClassCleanup]
    public static async Task Stop()
    {
        if (site is null)
            return;

        client.Dispose();
        await server.DisposeAsync();
    }

    [TestInitialize]
    public void RequireAWaitlist()
    {
        if (site is null)
        {
            Assert.Inconclusive("No sample collects a waitlist.");
        }
    }

    [TestMethod]
    public async Task AVisitor_Should_JoinConfirmAndLeave()
    {
        using var joined = await Join("ana@example.com");
        Assert.AreEqual(HttpStatusCode.NoContent, joined.StatusCode);

        var email = emails.To("ana@example.com").Single();
        var confirm = Regex.Match(email.Body, "href=\"([^\"]+/waitlist/confirm\\?token=([0-9a-f]+))\"");
        Assert.Contains("/waitlist/unsubscribe?token=", email.Body);
        Assert.IsTrue(confirm.Success, email.Body);

        using var page = await client.GetAsync(new Uri(confirm.Groups[1].Value).PathAndQuery);
        Assert.AreEqual(HttpStatusCode.OK, page.StatusCode, "The link in the email opens a page.");

        var token = confirm.Groups[2].Value;
        using var confirmed = await Post($"api/waitlist/confirm?token={token}");
        Assert.AreEqual(HttpStatusCode.NoContent, confirmed.StatusCode);

        // The mail app's own Unsubscribe button posts to the address in the email's header
        var oneClick = new Uri(email.Headers["List-Unsubscribe"].Trim('<', '>'));
        Assert.AreEqual("List-Unsubscribe=One-Click", email.Headers["List-Unsubscribe-Post"]);
        using var left = await Post(oneClick.PathAndQuery, new FormUrlEncodedContent([new("List-Unsubscribe", "One-Click")]));
        Assert.AreEqual(HttpStatusCode.NoContent, left.StatusCode);
        Assert.IsNull(await Entry(token), "Whoever leaves isn't kept.");

        using var leftAgain = await Post($"api/waitlist/unsubscribe?token={token}");
        Assert.AreEqual(HttpStatusCode.NoContent, leftAgain.StatusCode);

        (await Join("ana@example.com")).Dispose();
        Assert.HasCount(2, emails.To("ana@example.com"), "Joining again starts over with a new confirmation.");
    }

    [TestMethod]
    public async Task Enter_Should_SendTheAddressJustTyped()
    {
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();

        await page.RunAndWaitForWebSocketAsync(() => page.GotoAsync(new Uri(server.Address, site!.Path).ToString()));
        await page.WaitForLoadStateAsync(Microsoft.Playwright.LoadState.NetworkIdle);

        var address = page.Locator(".lp-waitlist-email input").First;
        // As slow as a person: an address sent within 2 seconds of the page is a bot's, answered the same way and dropped.
        await address.PressSequentiallyAsync("enter@example.com", new() { Delay = 150 });
        await address.PressAsync("Enter");

        await Microsoft.Playwright.Assertions.Expect(page.Locator(".lp-waitlist-done")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        Assert.HasCount(1, emails.To("enter@example.com"));
    }

    [TestMethod]
    public async Task AConfirmationThatCantBeSent_Should_LeaveTheFormReadyForAnotherTry()
    {
        var mailServer = new RecordingEmailSender { Sending = _ => throw new InvalidOperationException("The mail server is down.") };
        await using var landing = await StartServer(mailServer);
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();

        await page.RunAndWaitForWebSocketAsync(() => page.GotoAsync(new Uri(landing.Address, site!.Path).ToString()));
        await page.WaitForLoadStateAsync(Microsoft.Playwright.LoadState.NetworkIdle);

        var address = page.Locator(".lp-waitlist-email input").First;
        await address.PressSequentiallyAsync("later@example.com", new() { Delay = 150 });
        await address.PressAsync("Enter");
        await Microsoft.Playwright.Assertions.Expect(page.Locator(".lp-waitlist-error")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Microsoft.Playwright.Assertions.Expect(address).ToHaveValueAsync("later@example.com");

        mailServer.Sending = _ => Task.CompletedTask;
        await address.PressAsync("Enter");
        await Microsoft.Playwright.Assertions.Expect(page.Locator(".lp-waitlist-done")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        Assert.HasCount(1, mailServer.To("later@example.com"));
    }

    [TestMethod]
    public async Task LeavingThePage_Should_NotStopTheConfirmation()
    {
        using var visit = new CancellationTokenSource();
        var mailServer = new RecordingEmailSender { Sending = cancellationToken => { visit.Cancel(); cancellationToken.ThrowIfCancellationRequested(); return Task.CompletedTask; } };
        await using var landing = await StartServer(mailServer);
        await using var scope = landing.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<WaitlistService>().JoinAsync(Request("gone@example.com"), siteUrl, visit.Token);

        Assert.HasCount(1, mailServer.To("gone@example.com"));
    }

    [TestMethod]
    public async Task ConfirmingWhileAnotherConfirmationIsSent_Should_Last()
    {
        var mailServer = new RecordingEmailSender();
        await using var landing = await StartServer(mailServer);
        await using var scope = landing.Services.CreateAsyncScope();
        var waitlist = scope.ServiceProvider.GetRequiredService<WaitlistService>();

        await waitlist.JoinAsync(Request("race@example.com"), siteUrl, default);
        var token = Token(mailServer.To("race@example.com").Single());

        clock.Now += TimeSpan.FromMinutes(11);
        mailServer.Sending = _ => waitlist.ConfirmAsync(token, default);
        await waitlist.JoinAsync(Request("race@example.com"), siteUrl, default);

        Assert.IsNotNull((await landing.Services.GetRequiredService<IWaitlistStore>().FindByTokenAsync(token, default))!.ConfirmedOn);
    }

    [TestMethod]
    public async Task JoiningAgain_Should_SendTheConfirmationAtMostEveryTenMinutes_AndThreeTimesInAll()
    {
        (await Join("ben@example.com")).Dispose();
        (await Join("ben@example.com")).Dispose();
        Assert.HasCount(1, emails.To("ben@example.com"));

        clock.Now += TimeSpan.FromMinutes(11);
        (await Join("ben@example.com")).Dispose();
        Assert.HasCount(2, emails.To("ben@example.com"));

        for (var i = 0; i < 3; i++)
        {
            clock.Now += TimeSpan.FromMinutes(11);
            (await Join("ben@example.com")).Dispose();
        }
        Assert.HasCount(3, emails.To("ben@example.com"));
    }

    /// <summary>Whoever types another person's address learns nothing from the answer. Its owner reads in their email that they are on the list.</summary>
    [TestMethod]
    public async Task AnAddressOnTheListAlready_Should_GetTheSameAnswer_AndAnEmailThatSaysSo()
    {
        using var first = await Join("mia@example.com");
        using var confirmed = await Post($"api/waitlist/confirm?token={Token(emails.To("mia@example.com").Single())}");

        clock.Now += TimeSpan.FromMinutes(11);
        using var again = await Join("mia@example.com");

        Assert.AreEqual(first.StatusCode, again.StatusCode);
        Assert.AreEqual(await first.Content.ReadAsStringAsync(), await again.Content.ReadAsStringAsync());

        Assert.HasCount(2, emails.To("mia@example.com"));
        var email = WebUtility.HtmlDecode(emails.To("mia@example.com").Last().Body);
        Assert.Contains(LandingStrings.WaitlistAlreadyJoined, email);
        Assert.DoesNotContain("/waitlist/confirm?token=", email);
        Assert.Contains("/waitlist/unsubscribe?token=", email);
    }

    [TestMethod]
    public async Task ASignUp_Should_KeepOnlyThePlatformsTheSiteKnows()
    {
        var request = Request("platforms@example.com") with { Platforms = [string.Join(',', Enumerable.Repeat("Web", 5_000)), new string('0', 5_000) + "99", "99", "Android"] };

        using var response = await client.SendAsync(LandingTestServer.From(NextVisitor(), HttpMethod.Post, "api/waitlist", JsonContent.Create(request, LandingJsonContext.Default.WaitlistJoinRequest)));

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.AreSequenceEqual(["Android"], (await Entry(Token(emails.To("platforms@example.com").Single())))!.Platforms);
    }

    [TestMethod]
    public async Task TheLaunchEmail_Should_GoOnceToWhoConfirmed_WhenAPlatformTheyWaitForIsLive()
    {
        if (LandingSites.All.FirstOrDefault(candidate => candidate.Platforms.Any(IsLive) && candidate.Platforms.All(IsLive) is false) is not { } launched)
        {
            Assert.Inconclusive("No sample is out on one platform and still coming to another.");
            return;
        }

        var live = launched.Platforms.First(IsLive);
        var coming = launched.Platforms.First(platform => IsLive(platform) is false);

        await using var scope = server.Services.CreateAsyncScope();
        var waitlist = scope.ServiceProvider.GetRequiredService<WaitlistService>();

        async Task Announce(string address, LandingPlatformLink platform, DateTimeOffset? confirmedOn)
        {
            var token = Guid.NewGuid().ToString("N");
            await scope.ServiceProvider.GetRequiredService<IWaitlistStore>().AddAsync(new() { Site = launched.Key, Email = address, Culture = "de-DE", Token = token, Platforms = [platform.Platform.ToString()], ConfirmedOn = confirmedOn }, default);

            for (var i = 0; i < 2; i++)
            {
                await waitlist.SendLaunchAnnouncementAsync((await Entry(token))!, siteUrl, default);
            }
        }

        await Announce("launched@example.com", live, clock.Now);
        await Announce("unconfirmed@example.com", live, confirmedOn: null);
        await Announce("still-waiting@example.com", coming, clock.Now);

        var email = emails.To("launched@example.com").Single();
        var body = WebUtility.HtmlDecode(email.Body);
        Assert.AreEqual($"{launched.Name} ist da", email.Subject);
        Assert.Contains(live.Url!, body);
        Assert.Contains($"/waitlist/unsubscribe?token=", body);
        Assert.Contains("List-Unsubscribe", email.Headers.Keys);
        Assert.Contains(launched.Company.LegalName, body);
        Assert.Contains(launched.Company.Address, body);
        Assert.IsEmpty(emails.To("unconfirmed@example.com"));
        Assert.IsEmpty(emails.To("still-waiting@example.com"));

        static bool IsLive(LandingPlatformLink platform) => platform is { Status: LandingPlatformStatus.Live, Url: not null };
    }

    [TestMethod]
    public async Task ABot_Should_SeeASuccessButGetNoEmail()
    {
        using var honeypot = await Join("bot@example.com", website: "https://spam.example");
        using var tooFast = await Join("fast@example.com", elapsedMilliseconds: 300);

        Assert.AreEqual(HttpStatusCode.NoContent, honeypot.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, tooFast.StatusCode);
        Assert.IsEmpty(emails.To("bot@example.com"));
        Assert.IsEmpty(emails.To("fast@example.com"));
    }

    [TestMethod]
    [DataRow("not-an-email")]
    [DataRow("someone@localhost")]
    public async Task AnInvalidAddress_Should_GetA400(string address)
    {
        using var response = await Join(address);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task AForgedHost_Should_NeverReachTheEmail()
    {
        using var response = await Join("cleo@example.com", host: "evil.example");

        Assert.AreEqual(HttpStatusCode.MisdirectedRequest, response.StatusCode);
        Assert.IsEmpty(emails.To("cleo@example.com"));

        await using var scope = server.Services.CreateAsyncScope();
        var form = DirectForm(scope, NextVisitor(), "http://evil.example/");
        await Assert.ThrowsExactlyAsync<WaitlistException>(() => form.JoinAsync(Request("cleo@example.com"), default));
        Assert.IsEmpty(emails.To("cleo@example.com"));
    }

    [TestMethod]
    [DataRow("trusted.example")]
    [DataRow("deployment.example")]
    public async Task ATrustedHost_Should_BeWhereTheEmailLinks(string host)
    {
        var address = $"dan@{host}";

        using var response = await Join(address, host: host);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains($"href=\"http://{host}/", emails.To(address).Single().Body);
    }

    [TestMethod]
    public async Task AnUnknownToken_Should_GetA404()
    {
        using var response = await Post("api/waitlist/confirm?token=00ff00ff");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task OneVisitor_Should_GetFiveTriesInTenMinutes()
    {
        var visitor = NextVisitor();

        for (var i = 0; i < 5; i++)
        {
            using var allowed = await Join($"try{i}@example.com", visitor);
            Assert.AreEqual(HttpStatusCode.NoContent, allowed.StatusCode, $"try {i + 1}");
        }

        using var refused = await Join("try5@example.com", visitor);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);

        // A whole office can share one address, and its people still open the links in their emails
        using var confirmed = await Post($"api/waitlist/confirm?token={Token(emails.To("try0@example.com").Single())}", visitor: visitor);
        Assert.AreEqual(HttpStatusCode.NoContent, confirmed.StatusCode);
    }

    [TestMethod]
    public async Task OneIPv6Network_Should_GetFiveTriesInTenMinutes()
    {
        for (var i = 0; i < 5; i++)
        {
            using var allowed = await Join($"network{i}@example.com", $"2001:db8::{i + 1}");
            Assert.AreEqual(HttpStatusCode.NoContent, allowed.StatusCode, $"try {i + 1}");
        }

        using var refused = await Join("network5@example.com", "2001:db8::6");
        Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    /// <summary>
    /// On Blazor Server, which runs a first visit under Blazor Auto, the form calls the service itself rather than the
    /// endpoints, and both take from one allowance: an address that uses both still gets five tries.
    /// </summary>
    [TestMethod]
    public async Task OneVisitor_OnBothPaths_Should_GetFiveTriesInTenMinutes()
    {
        var visitor = NextVisitor();

        for (var i = 0; i < 3; i++)
        {
            using var allowed = await Join($"both{i}@example.com", visitor);
            Assert.AreEqual(HttpStatusCode.NoContent, allowed.StatusCode, $"try {i + 1}");
        }

        await using var scope = server.Services.CreateAsyncScope();
        var form = DirectForm(scope, visitor);

        for (var i = 3; i < 5; i++)
        {
            await form.JoinAsync(Request($"both{i}@example.com"), default);
        }

        var refusedOnTheCircuit = await Assert.ThrowsExactlyAsync<WaitlistException>(() => form.JoinAsync(Request("both5@example.com"), default));
        Assert.AreEqual(LandingStrings.WaitlistTooManyRequests, refusedOnTheCircuit.Message);

        using var refused = await Join("both6@example.com", visitor);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    private static async Task<LandingTestServer> StartServer(RecordingEmailSender mailServer)
    {
        return await new LandingTestServer().Start(
            before: builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(clock);
                builder.Configuration["TrustedOrigins:0"] = "http://trusted.example";
                // Where the CD adds the deployment's own address, next to the entries of appsettings.json
                builder.Configuration["TrustedOrigins:100"] = "http://deployment.example";
            },
            after: services =>
            {
                services.AddFluentEmail("noreply@example.com");
                services.AddSingleton<ISender>(mailServer);
            });
    }

    private static DirectWaitlistClient DirectForm(AsyncServiceScope scope, string visitor, string baseUri = "http://trusted.example/")
    {
        var connection = new HttpContextAccessor { HttpContext = new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(visitor) } } };

        return ActivatorUtilities.CreateInstance<DirectWaitlistClient>(scope.ServiceProvider, new SiteNavigationManager(baseUri), connection);
    }

    private static Task<HttpResponseMessage> Join(string address, string? visitor = null, string? website = null, long elapsedMilliseconds = 4000, string? host = null)
    {
        var request = Request(address) with { Website = website, ElapsedMilliseconds = elapsedMilliseconds };

        var message = LandingTestServer.From(visitor ?? NextVisitor(), HttpMethod.Post, "api/waitlist", JsonContent.Create(request, LandingJsonContext.Default.WaitlistJoinRequest));
        message.Headers.Host = host;

        return client.SendAsync(message);
    }

    private static WaitlistJoinRequest Request(string address) => new() { Site = site!.Key, Email = address, Culture = "en-US", ElapsedMilliseconds = 4000 };

    private static Task<HttpResponseMessage> Post(string url, HttpContent? content = null, string? visitor = null) => client.SendAsync(LandingTestServer.From(visitor ?? NextVisitor(), HttpMethod.Post, url, content));

    private static string Token(FluentEmail.Core.Models.EmailData confirmation) => Regex.Match(confirmation.Body, "/waitlist/confirm\\?token=([0-9a-f]+)").Groups[1].Value;

    private static Task<WaitlistEntry?> Entry(string token) => server.Services.GetRequiredService<IWaitlistStore>().FindByTokenAsync(token, default);

    private static string NextVisitor() => $"203.0.113.{Interlocked.Increment(ref visitors)}";

    private sealed class SiteNavigationManager : NavigationManager
    {
        public SiteNavigationManager(string baseUri) => Initialize(baseUri, baseUri);
    }
}
