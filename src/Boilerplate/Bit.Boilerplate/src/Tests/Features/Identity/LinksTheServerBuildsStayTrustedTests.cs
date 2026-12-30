using System.Web;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The links in the e-mails the app sends are built from what an anonymous caller sends: a return-url, an origin, the
/// Host header. Whatever the caller sends, the link leads to the app, or nothing is sent.
/// </summary>
[TestClass]
public class LinksTheServerBuildsStayTrustedTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task LinksTheServerBuildsStayTrusted()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["TrustedOrigins:0"] = "https://*.contoso.com").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        // A return-url that leaves the app is replaced in the confirmation e-mail, which anyone can have sent to any address...
        var email = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => identityController.SendOtp(new() { Email = email, ReturnUrl = "https://evil.example/login" }, null, cancellationToken),
            "A new account isn't confirmed yet, which is what SendOtp answers after mailing its confirmation.");
        var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        AssertLeadsOnlyToTheApp(server, confirmation.Link!);

        // ...and in the reset-password e-mail, where a network-path reference is a well-formed relative url...
        await identityController.ConfirmEmail(new() { Email = email, Token = confirmation.Token }, cancellationToken);
        await identityController.SendResetPasswordToken(new() { Email = email, ReturnUrl = "//evil.example/login" }, cancellationToken);
        var reset = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);
        AssertLeadsOnlyToTheApp(server, reset.Link!);

        // ...while one inside the app survives, so a reset started from a page brings the user back to it. Another account,
        // since a reset can't be asked for again right away.
        var (anotherEmail, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await identityController.SendResetPasswordToken(new() { Email = anotherEmail, ReturnUrl = "/settings/sessions" }, cancellationToken);
        var inAppReset = await server.WaitForCapturedEmail(anotherEmail, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);
        Assert.AreEqual("/settings/sessions", ReturnUrlOf(inAppReset.Link!));

        // The origin a request names is where the links go. One that isn't a url, one the app doesn't trust, and a trusted
        // host carrying more than a path base, or a name before it, whose rest would end up in the e-mail's text, are refused: a bad request,
        // never a server fault, and nothing is sent. An empty one counts as none.
        string[] refusedOrigins = ["notaurl", "/relative", "https://evil.example", "http://localhost/%22%20{{UserEmail}}:%20%22ceo@corp.com%22", "http://localhost/?next=https://evil.example", "http://localhost/#fragment", "https://your-bank.com@app.contoso.com"];
        string[] acceptedOrigins = ["http://localhost:5030/", "http://localhost/app/"];

        foreach (var origin in (string[])[.. refusedOrigins, .. acceptedOrigins, "", " "])
        {
            var address = MagicLinkSignInUtils.NewTestEmail();

            var exception = await Assert.ThrowsAsync<Exception>(
                () => identityController.WithQuery("origin", origin).SendOtp(new() { Email = address }, null, cancellationToken));

            Assert.IsInstanceOfType<KnownException>(exception, $"The origin '{origin}' faulted the server: {exception}");

            if (refusedOrigins.Contains(origin))
            {
                Assert.IsFalse(WasMailed(server, address), $"An e-mail was sent with links on the origin '{origin}'.");
            }
            else if (acceptedOrigins.Contains(origin))
            {
                // The app's pages sit at the root of its host (its base href is "/"), so the links take the origin's scheme,
                // host and port, while a path base it carries is accepted but not put in front of their paths.
                var sent = await server.WaitForCapturedEmail(address, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
                Assert.AreEqual(new Uri(origin).GetLeftPart(UriPartial.Authority), sent.Link!.GetLeftPart(UriPartial.Authority), "A trusted origin is where the links go.");
            }
        }

        // The X-Origin header, which the app's own clients send, is held to the same rules.
        using var httpClient = server.CreateRawHttpClient();
        var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

        async Task<HttpResponseMessage> SendOtp(string address, string? xOrigin = null, string? host = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Identity/SendOtp")
            {
                Content = JsonContent.Create(new IdentityRequestDto { Email = address }, jsonOptions.GetTypeInfo<IdentityRequestDto>())
            };

            if (xOrigin is not null)
            {
                request.Headers.Add("X-Origin", xOrigin);
            }

            if (host is not null)
            {
                request.Headers.Host = host;
            }

            return await httpClient.SendAsync(request, cancellationToken);
        }

        foreach (var origin in (string[])["notaurl", "https://evil.example"])
        {
            var address = MagicLinkSignInUtils.NewTestEmail();
            using var response = await SendOtp(address, xOrigin: origin);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, $"The X-Origin '{origin}' must be a bad request, never a server fault.");
            Assert.IsFalse(WasMailed(server, address));
        }

        // A forged Host header doesn't decide where the links point either: with no origin they go to the app's own
        // address, and the forged host named as the origin is refused.
        var forgedHostAddress = MagicLinkSignInUtils.NewTestEmail();
        using (await SendOtp(forgedHostAddress, host: "evil.example")) { }
        var forgedHostEmail = await server.WaitForCapturedEmail(forgedHostAddress, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        AssertLeadsOnlyToTheApp(server, forgedHostEmail.Link!);

        var forgedOriginAddress = MagicLinkSignInUtils.NewTestEmail();
        using (var response = await SendOtp(forgedOriginAddress, xOrigin: "http://evil.example/", host: "evil.example"))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.IsFalse(WasMailed(server, forgedOriginAddress));
    }

    /// <summary>The mailed sign-in link brings the user back to the page of the app the sign-in started from.</summary>
    [TestMethod]
    public async Task TheMailedSignInLink_Should_CarryOnlyAReturnUrlOfTheApp()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();
        var user = await TestUser.Create(server, cancellationToken);

        (string ReturnUrl, string? InTheLink)[] requests =
        [
            ("/settings/sessions", "/settings/sessions"),
            ("settings/sessions", "settings/sessions"),
            ("https://example.com/settings", null),
            ("//example.com/settings", null)
        ];

        foreach (var (returnUrl, inTheLink) in requests)
        {
            await TestAccountUtils.ResetOtpAndLockoutState(server, user.Email, cancellationToken);
            await identityController.SendOtp(new() { Email = user.Email, ReturnUrl = returnUrl }, null, cancellationToken);

            var signIn = await server.WaitForCapturedEmail(user.Email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
            Assert.AreEqual(inTheLink, ReturnUrlOf(signIn.Link!), $"The return-url in the link when '{returnUrl}' was asked for.");
        }
    }

    private static void AssertLeadsOnlyToTheApp(AppTestServer server, Uri link)
    {
        Assert.AreEqual(server.WebAppAddress.GetLeftPart(UriPartial.Authority), link.GetLeftPart(UriPartial.Authority), $"The e-mailed link {link} leaves the app.");

        var returnUrl = ReturnUrlOf(link);
        Assert.IsTrue(returnUrl is null || Uri.IsAppRelativeUrl(returnUrl), $"The e-mailed link {link} sends its reader on to '{returnUrl}'.");
    }

    private static string? ReturnUrlOf(Uri link) => HttpUtility.ParseQueryString(link.Query)["return-url"];

    private static bool WasMailed(AppTestServer server, string email)
    {
        return server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Any(e => e.IsTo(email));
    }
}
