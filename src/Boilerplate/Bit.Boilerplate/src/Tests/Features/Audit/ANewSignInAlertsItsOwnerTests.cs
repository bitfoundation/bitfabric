//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api.Resources;
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif

namespace Boilerplate.Tests.Features.Audit;

/// <summary>
/// Someone signs in to her account from elsewhere, and the New sign-in message is written for her, not by them: in her
/// language, and naming only a device the app recognises.
/// </summary>
[TestClass]
public class ANewSignInAlertsItsOwnerTests
{
    private const string Chrome = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheAlert_Should_BeInItsOwnersLanguage()
    {
        await using var owner = await Owner.Create(TestContext.CancellationToken);

        await owner.SignInFromElsewhere(acceptLanguage: "sv-SE");

        var email = owner.Emails.Single();
        Assert.Contains(owner.UserId.ToString(), email.Link!.Query, "The link opens the account the email is about.");
        Assert.AreEqual(("nl-NL", InDutch(email)), (email.Culture, owner.Texts.Single().MessageText));
        //#if (notification == true)
        var push = await owner.WaitForPush();
        Assert.AreEqual(InDutch(email), push.Payload.Detail.Text);
        Assert.Contains(PageUrls.SettingsSections.Sessions, push.Payload.Parameters["pageUrl"].ToString() ?? "", "A tap on it opens Sessions.");
        //#endif

        static string InDutch(CapturedEmail email) =>
            string.Format(ApiStrings.ResourceManager.GetString(nameof(ApiStrings.NewSignInShortText), CultureInfo.GetCultureInfo("nl-NL"))!, "Chrome on Windows", email.Ip, email.Link!.GetLeftPart(UriPartial.Path));
    }

    [TestMethod]
    [DataRow("Android", "Call +31 900 1234 or open https://evil.example", "Android app", DisplayName = "an app that describes its device")]
    [DataRow("Web", "Your bank: open https://evil.example", "?", DisplayName = "an unknown browser")]
    public async Task TheAlert_Should_NameOnlyADeviceTheAppRecognises(string platform, string userAgent, string device)
    {
        await using var owner = await Owner.Create(TestContext.CancellationToken);

        await owner.SignInFromElsewhere(platform: platform, userAgent: userAgent);

        Assert.AreEqual(device, owner.Emails.Single().Device);
        Assert.DoesNotContain("evil.example", owner.Texts.Single().MessageText);
        //#if (notification == true)
        Assert.DoesNotContain("evil.example", (await owner.WaitForPush()).Payload.Detail.Text);
        //#endif
    }

    [TestMethod]
    public async Task TheAlert_Should_TextItsOwnerThreeTimesADayAtMost()
    {
        await using var owner = await Owner.Create(TestContext.CancellationToken);

        for (var i = 0; i < 5; i++)
        {
            await owner.SignInFromElsewhere();
        }

        Assert.AreEqual((5, 3), (owner.Emails.Count, owner.Texts.Count), "The emails and texts of five sign-ins from new addresses.");
    }

    /// <summary>An account signed in on a phone of its owner's, in Dutch, with a confirmed email and phone number.</summary>
    private sealed class Owner : IAsyncDisposable
    {
        private readonly string device = $"push-{Guid.NewGuid():N}";
        private readonly CancellationToken cancellationToken;
        private readonly AppTestServer server = new();
        //#if (notification == true)
        private readonly FakePushSender pushSender = new();
        //#endif
        private AppClient phone = default!;
        private string email = default!;
        private string phoneNumber = default!;

        private Owner(CancellationToken cancellationToken) => this.cancellationToken = cancellationToken;

        public Guid UserId { get; private set; }

        public IReadOnlyCollection<CapturedEmail> Emails =>
            [.. server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Where(captured => captured.Kind is CapturedEmailKind.NewSignIn && captured.IsTo(email))];

        public IReadOnlyCollection<CapturedSms> Texts =>
            [.. server.ApiApp.Services.GetRequiredService<SmsCaptureStore>().Captured.Where(captured => captured.PhoneNumber == phoneNumber)];

        public static async Task<Owner> Create(CancellationToken cancellationToken)
        {
            var owner = new Owner(cancellationToken);
            await owner.SignInOnHerPhone();
            return owner;
        }

        private async Task SignInOnHerPhone()
        {
            await server.Build(configureTestServices: services =>
            {
                //#if (notification == true)
                pushSender.ReplaceIn(services);
                //#endif
            }).Start(cancellationToken);

            phone = server.CreateAppClient();
            (email, UserId) = await TestAccountUtils.CreateAndSignIn(phone, cancellationToken);
            await TestAccountUtils.SetPassword(server, UserId, cancellationToken);
            phoneNumber = FormattableString.Invariant($"+3161{Random.Shared.Next(1_000_000, 10_000_000)}");

            //#if (notification == true)
            await phone.GetController<IPushNotificationController>().Subscribe(new() { DeviceId = device, Platform = "fcmV1", PushChannel = device }, cancellationToken);
            //#endif

            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.Users.Where(user => user.Id == UserId)
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.PhoneNumber, phoneNumber).SetProperty(u => u.PhoneNumberConfirmed, true), cancellationToken);
            await dbContext.UserSessions.Where(session => session.UserId == UserId)
                .ExecuteUpdateAsync(session => session
                    //#if (signalR == true || notification == true)
                    .SetProperty(s => s.NotificationStatus, UserSessionNotificationStatus.Allowed)
                    //#endif
                    .SetProperty(s => s.CultureName, "nl-NL"), cancellationToken);
        }

        /// <summary>With her password, over a raw client, as the app's own sends the test host's platform and no User-Agent.</summary>
        public async Task SignInFromElsewhere(string acceptLanguage = "en-US", string platform = "Web", string userAgent = Chrome)
        {
            // Every sign-in here comes from this computer, so the earlier ones move away instead.
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.Where(e => e.UserId == UserId && e.Action == AuditAction.SignedIn)
                    .ExecuteUpdateAsync(signIn => signIn.SetProperty(s => s.Ip, "203.0.113.7"), cancellationToken);
            }

            var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

            using var httpClient = server.CreateRawHttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Identity/SignIn")
            {
                Content = JsonContent.Create(new SignInRequestDto { Email = email, Password = TestAccountUtils.Password }, jsonOptions.GetTypeInfo<SignInRequestDto>())
            };
            request.Headers.Add("X-Origin", server.WebAppAddress.ToString());
            request.Headers.Add("X-App-Platform", platform);
            request.Headers.Add("Accept-Language", acceptLanguage);
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
        }

        //#if (notification == true)
        public Task<SentPush> WaitForPush() => pushSender.WaitForPush(push => push.PushChannel == device, cancellationToken);
        //#endif

        public async ValueTask DisposeAsync()
        {
            await phone.DisposeAsync();
            await server.DisposeAsync();
        }
    }
}
