//+:cnd:noEmit
using Microsoft.AspNetCore.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (signalR == true)
using Boilerplate.Tests.Features.Chatbot;
using static Boilerplate.Tests.Features.Chatbot.TestVoiceCall;
//#endif

namespace Boilerplate.Tests.Features.AppSettings;

/// <summary>The switches on the App settings page that turn a feature on or off, or decide for whom (See <see cref="FeatureSwitches"/>).</summary>
[TestClass]
public class FeatureSwitchesTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>Each switch offers only the states that make sense for it, and a state it doesn't offer is never applied, whoever saves it.</summary>
    [TestMethod]
    public void ASwitchOffersOnlyItsOwnStates()
    {
        var settings = AppSettingsCatalog.ToDtos(typeof(SharedSettings), new ConfigurationBuilder().Build());

        Assert.IsTrue(settings.Where(s => s.Key.StartsWith($"{nameof(SharedSettings.FeatureSwitches)}:", StringComparison.Ordinal)).All(s => s.Group is AppSettingGroup.Features));
        //#if (signalR == true)

        Assert.AreSequenceEqual(["Off", "SignedIn", "Everyone"], settings.Single(s => s.Key == "FeatureSwitches:AiChat").Choices);
        Assert.AreSequenceEqual(["Off", "SignedIn"], settings.Single(s => s.Key == "FeatureSwitches:VoiceCalls").Choices, "A visitor who isn't signed in can't be offered a paid call.");
        Assert.IsEmpty(AppSettingsCatalog.Filter(typeof(SharedSettings), [new("FeatureSwitches:VoiceCalls", "Everyone")]));
        //#endif
    }

    /// <summary>
    /// With sign-up closed, no way in creates an account: signing up, nor a one-time code or a magic link for an address
    /// that has none. An account that exists, such as an invitee's, still confirms and signs in.
    /// </summary>
    [TestMethod]
    public async Task ClosedSignUpCreatesNoAccount()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            //#if (captcha == "reCaptcha")
            Identity.RecaptchaStandIn.AcceptEveryAnswer(services);
            //#endif
        }, configureTestConfiguration: configuration => configuration["FeatureSwitches:SignUp"] = "false").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var newcomer = MagicLinkSignInUtils.NewTestEmail();

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SignUp(new()
        {
            UserName = Guid.NewGuid().ToString(),
            Email = newcomer,
            Password = "Newcomer-Password-1",
            //#if (captcha == "reCaptcha")
            GoogleRecaptchaResponse = "test"
            //#endif
        }, cancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = newcomer }, null, cancellationToken));
        Assert.IsFalse(await HasAccount(server, newcomer), "Closed sign-up created an account.");

        // ---- An account made another way, as an invitation makes one, still confirms and signs in ----
        var invitee = MagicLinkSignInUtils.NewTestEmail();

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            // The members role it gets is the tenant of the request's domain.
            var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            httpContext.Request.Scheme = server.WebAppAddress.Scheme;
            httpContext.Request.Host = new HostString(server.WebAppAddress.Authority);
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

            await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateUserWithMembersRole(new IdentityRequestDto { Email = invitee });
        }

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = invitee }, null, cancellationToken), "An unconfirmed account is asked to confirm first.");
        var confirmation = await server.WaitForCapturedEmail(invitee, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        var tokens = await identityController.ConfirmEmail(new() { Email = invitee, Token = confirmation.Token }, cancellationToken);

        Assert.IsFalse(string.IsNullOrEmpty(tokens.AccessToken), "The invitee couldn't sign in.");
    }

    /// <summary>With the switch off, the profile keeps the birth date and gender it has, whatever an older app still sends.</summary>
    [TestMethod]
    public async Task BirthDateAndGenderStayWhenTheSwitchIsOff()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["FeatureSwitches:BirthDateAndGender"] = "false").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        var userController = client.GetController<IUserController>();

        var updated = await userController.Update(new() { FullName = "Sara", BirthDate = new DateTimeOffset(1990, 5, 4, 0, 0, 0, TimeSpan.Zero), Gender = Gender.Female }, cancellationToken);

        Assert.AreEqual("Sara", updated.FullName);
        Assert.IsNull(updated.BirthDate);
        Assert.IsNull(updated.Gender);
    }
    //#if (signalR == true)

    /// <summary>
    /// The server refuses what a switch turns off, whatever the app still shows: a call while calls or the chat are off,
    /// and a question in the chat from a visitor who isn't signed in while the chat is for signed-in users.
    /// </summary>
    [TestMethod]
    [DataRow("FeatureSwitches:VoiceCalls")]
    [DataRow("FeatureSwitches:AiChat")]
    public async Task ATurnedOffCallIsRefused(string switchKey)
    {
        var cancellationToken = TestContext.CancellationToken;
        var realtime = new TestRealtimeCallClient();

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => ReplaceTheProvider(services, realtime),
                           configureTestConfiguration: configuration => configuration[switchKey] = nameof(FeatureAccess.Off)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Start(client, cancellationToken));
        Assert.IsEmpty(realtime.Calls, "A call reached the provider while it was off.");
    }

    [TestMethod]
    public async Task AChatForSignedInUsersAnswersNoVisitor()
    {
        var cancellationToken = TestContext.CancellationToken;
        var chatClient = new TestChatClient();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<Microsoft.Extensions.AI.IChatClient>(chatClient)),
                           configureTestConfiguration: configuration =>
                           {
                               configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";
                               configuration["FeatureSwitches:AiChat"] = nameof(FeatureAccess.SignedIn);
                           }).Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = TestAiChatPanel.SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);

        await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);
        var refused = await panel.Ask("Hello", cancellationToken: cancellationToken);

        Assert.AreEqual(Bit.BlazorUI.BitAiMessageStatus.Failed, refused.Status);
        Assert.IsEmpty(chatClient.ReceivedConversations, "A visitor's question reached the model.");
    }
    //#endif

    private static async Task<bool> HasAccount(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var normalizedEmail = email.ToUpperInvariant();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedEmail == normalizedEmail);
    }
}
