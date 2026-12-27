using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Identity.OAuth;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Bit.Fabric.Workbench.Components.Pages.AppPages;
using Bit.Fabric.Workbench.Components.Pages.AppPages.OAuth.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using Bit.Fabric.Workbench.Components.Pages.Showcases.Theme;
using Bit.Fabric.Workbench.Infrastructure.Services.StandIns;
using BunitContext = Bunit.BunitContext;

namespace Bit.Fabric.WorkbenchTests.Features.AppPages;

/// <summary>What the stand-ins answer in place of the server, refusals and failures included, in the cases a page's switches and data states pick.</summary>
[TestClass, TestCategory("UnitTest")]
public class ServerAnswersTests
{
    public TestContext TestContext { get; set; } = default!;

    private static readonly WorkbenchScenario plain = new();

    /// <summary>The services of a view on this scenario.</summary>
    private static BunitContext View(WorkbenchScenario scenario)
    {
        var view = WorkbenchBunit.Create();
        view.Services.GetRequiredService<WorkbenchScenarioState>().Set(scenario);
        return view;
    }

    [TestMethod]
    public async Task ASaveInTheErrorState_Should_FailOnceAndThenWork()
    {
        await using var view = View(plain with { Data = WorkbenchDataState.Error });
        var identity = view.Services.GetRequiredService<IIdentityController>();

        await Assert.ThrowsExactlyAsync<TransientException>(() => identity.SignUp(new(), TestContext.CancellationToken));
        await identity.SignUp(new(), TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow(SignInHost.WrongPassword, nameof(AppStrings.InvalidUserCredentials))]
    [DataRow(SignInHost.LockedOut, nameof(AppStrings.UserLockedOut))]
    [DataRow(SignInHost.NotConfirmed, nameof(AppStrings.UserIsNotConfirmed))]
    public async Task ThePickedAnswerToAPassword_Should_BeTheServersRefusal(string answer, string expectedKey)
    {
        await using var view = View(plain.WithSwitch(SignInHost.AnswerSwitch, answer));
        var identity = view.Services.GetRequiredService<IIdentityController>();

        var refusal = await Assert.ThrowsAsync<KnownException>(() => identity.SignIn(new() { Email = "yas@bitfabric.co", Password = "123456" }, TestContext.CancellationToken));

        Assert.AreEqual(expectedKey, refusal.Key);
    }

    [TestMethod]
    [DataRow(WorkbenchIdentityController.ExpiredCode, nameof(AppStrings.ExpiredToken))]
    [DataRow(WorkbenchIdentityController.TwoStepOn, nameof(AppStrings.ResetPasswordTwoFactorCodeRequired))]
    public async Task ThePickedAnswerToANewPassword_Should_BeTheServersRefusal(string answer, string expectedKey)
    {
        await using var view = View(plain.WithSwitch(WorkbenchIdentityController.ResetSwitch, answer));
        var identity = view.Services.GetRequiredService<IIdentityController>();

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identity.ResetPassword(new(), TestContext.CancellationToken));

        Assert.AreEqual(expectedKey, refusal.Key);
    }

    [TestMethod]
    public async Task ACurrentPasswordThatIsWrong_Should_BeRefused()
    {
        await using var view = View(plain);
        var user = view.Services.GetRequiredService<IUserController>();

        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => user.ChangePassword(new() { OldPassword = WorkbenchUserController.WrongPassword, NewPassword = "123456" }, TestContext.CancellationToken));
        await user.ChangePassword(new() { OldPassword = "123456", NewPassword = "1234567" }, TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ASecondConfirmationCodeTooSoon_Should_SayHowLongToWait()
    {
        await using var view = View(plain);
        var user = view.Services.GetRequiredService<IUserController>();

        await user.SendElevatedAccessToken(TestContext.CancellationToken);

        var refusal = await Assert.ThrowsExactlyAsync<TooManyRequestsException>(() => user.SendElevatedAccessToken(TestContext.CancellationToken));

        Assert.IsTrue(refusal.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn));
        Assert.IsGreaterThan(TimeSpan.Zero, tryAgainIn);
    }

    [TestMethod]
    public async Task SigningAUserOutEverywhere_Should_KeepTheAdminsOwnSessionAndTheConnectedApps()
    {
        await using var view = View(plain);
        var users = view.Services.GetRequiredService<IUserManagementController>();
        var me = WorkbenchClaims.UserIdOf(0);
        var before = await users.GetUserSessions(me, TestContext.CancellationToken);

        await users.RevokeAllUserSessions(me, TestContext.CancellationToken);

        var after = await users.GetUserSessions(me, TestContext.CancellationToken);

        Assert.IsGreaterThan(1, before.Count(session => session.OAuthClientName is null));
        Assert.HasCount(1, after.Where(session => session.OAuthClientName is null));
        Assert.HasCount(before.Count(session => session.OAuthClientName is not null), after.Where(session => session.OAuthClientName is not null));
    }

    [TestMethod]
    public async Task EveryAppThatAsksForConsent_Should_BeOnItsOwnSwitch()
    {
        var known = await Review(null);
        Assert.IsTrue(known.IsPreRegistered);
        Assert.IsEmpty(known.DeniedScopes);

        Assert.IsNotEmpty((await Review(WorkbenchOAuthController.DeniedScopeCase)).DeniedScopes);
        Assert.IsFalse((await Review(WorkbenchOAuthController.SelfDescribedCase)).IsPreRegistered);

        Assert.IsFalse(known.ElevatedAccessRequired);
        Assert.IsTrue((await Review(WorkbenchOAuthController.DevMcpCase)).ElevatedAccessRequired);

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Review(WorkbenchOAuthController.TwoFactorCase));
        Assert.AreEqual(nameof(AppStrings.OAuthErrorTwoFactorRequired), refusal.Key);

        async Task<Bit.Fabric.Shared.Features.Identity.OAuth.Dtos.OAuthConsentDto> Review(string? appCase)
        {
            await using var view = View(plain.WithSwitch(WorkbenchOAuthController.CaseSwitch, appCase));
            return await view.Services.GetRequiredService<IOAuthController>().Review(new(), TestContext.CancellationToken);
        }
    }

    [TestMethod]
    public async Task AnAnswerToTheAskingApp_Should_SayWhereTheBrowserGoes()
    {
        await using var view = View(plain);
        var oauth = view.Services.GetRequiredService<IOAuthController>();

        foreach (var answer in new[] { oauth.Approve(new(), TestContext.CancellationToken), oauth.Deny(new(), TestContext.CancellationToken) })
        {
            Assert.AreEqual(nameof(WorkbenchStrings.OAuthLeavesNote), (await Assert.ThrowsExactlyAsync<BadRequestException>(() => answer)).Key);
        }
    }

    [TestMethod]
    public async Task ThePagesThatLoadGooglesButton_Should_BeTheOnesThatPickIt()
    {
        await using var view = View(plain);

        Assert.IsNull(view.Services.GetRequiredService<Bit.Fabric.Client.Core.ClientCoreSettings>().GoogleClientId);
        Assert.AreEqual(SignInHost.NoOneTap, SignInHost.Pick(plain, SignInHost.OneTapSwitch));
    }

    [TestMethod]
    public async Task ATenantThatIsLeft_Should_StayAsAnInvitation()
    {
        await using var view = View(plain with { User = 2 });
        var user = view.Services.GetRequiredService<IUserController>();

        await user.LeaveTenant(WorkbenchClaims.TenantId, TestContext.CancellationToken);

        Assert.AreEqual(TenantMembershipStatus.Invited, (await user.GetTenants(TestContext.CancellationToken)).Single(tenant => tenant.Id == WorkbenchClaims.TenantId).CurrentUserMembershipStatus);
    }

    [TestMethod]
    public void SomeoneWhoOnlyLooks_Should_HoldNoFeatureThatChangesAnything()
    {
        var mina = WorkbenchDemoUsers.All.Single(user => user.Role is WorkbenchDemoUsers.SupportRole);

        Assert.IsNotNull(mina.Features);
        Assert.Contains(AppFeatures.Management.Users_View, mina.Features);
        Assert.DoesNotContain(AppFeatures.Management.Users_Manage, mina.Features);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow(WorkbenchStatusPageService.Outage, nameof(WorkbenchStrings.StatusSampleOutage))]
    [DataRow(WorkbenchStatusPageService.Maintenance, nameof(WorkbenchStrings.StatusSampleMaintenance))]
    public async Task TheStatusPage_Should_SayWhatTheThemePagesOverlayPicks(string? overlay, string? expectedTitleKey)
    {
        await using var view = View(plain.WithSwitch(ThemePage.OverlaySwitch, overlay));

        var notice = await view.Services.GetRequiredService<StatusPageService>().GetNotice(TestContext.CancellationToken);

        if (expectedTitleKey is null)
        {
            Assert.IsNull(notice);
            return;
        }

        Assert.IsNotNull(notice);
        Assert.AreEqual(WorkbenchStrings.ResourceManager.GetString(expectedTitleKey), notice.Title);
    }

    [TestMethod]
    public async Task EachSuggestionOfTheChat_Should_BringItsOwnKindOfAnswer()
    {
        await using var view = View(plain);
        var broker = view.Services.GetRequiredService<BitAiApprovalBroker>();
        var hub = ActivatorUtilities.CreateInstance<Hub>(view.Services);

        var tooFast = (BitAiErrorEvent)(await Ask(WorkbenchStrings.AiChatAskTooFast)).Single();
        Assert.AreEqual(BitAiErrorKind.RateLimit, tooFast.Error.Kind);

        Assert.IsInstanceOfType<BitAiErrorEvent>((await Ask(WorkbenchStrings.AiChatAskFailure))[^1]);
        Assert.AreEqual(AiChatProtocol.Tools.RequestHumanFollowUp, (await Ask(WorkbenchStrings.AiChatAskPerson)).OfType<BitAiToolCallStartedEvent>().Single().ToolName);

        var suggestions = (await Ask("Hello")).OfType<BitAiFollowUpsEvent>().Single();
        Assert.Contains(WorkbenchStrings.AiChatAskApproval, suggestions.FollowUps);

        // The answer waits for the user's decision, and goes on once it's there.
        List<BitAiEvent> events = [];
        var decided = Task.CompletedTask;
        await foreach (var evt in hub.Ask(WorkbenchStrings.AiChatAskApproval, TestContext.CancellationToken))
        {
            events.Add(evt);

            if (evt is BitAiToolApprovalRequestedEvent asked)
            {
                decided = Decide(asked.ToolCallId);
            }
        }

        await decided;
        Assert.IsInstanceOfType<BitAiMessageCompletedEvent>(events[^1]);

        async Task Decide(string callId)
        {
            while (broker.TrySubmit(new(callId, AiChatProtocol.Tools.ClearAppFiles, BitAiApprovalDecision.Rejected)) is false)
            {
                await Task.Delay(10, TestContext.CancellationToken);
            }
        }

        async Task<List<BitAiEvent>> Ask(string question)
        {
            List<BitAiEvent> answer = [];
            await foreach (var evt in hub.Ask(question, TestContext.CancellationToken))
            {
                answer.Add(evt);
            }

            return answer;
        }
    }

    /// <summary>The view's language holds until the answer's end, which its reader's own language would otherwise take over.</summary>
    [TestMethod]
    public async Task InPersian_TheChatsSuggestions_Should_BringTheirAnswersInPersian()
    {
        await using var view = View(plain);
        var persian = CultureInfoManager.GetCultureInfo("fa-IR")!;
        var hub = ActivatorUtilities.CreateInstance<Hub>(view.Services);

        List<BitAiEvent> answer = [];
        await foreach (var evt in hub.Ask(Text(nameof(WorkbenchStrings.AiChatAskSteps)), TestContext.CancellationToken, persian.LCID))
        {
            answer.Add(evt);
        }

        Assert.AreSequenceEqual([AppText(nameof(AppStrings.AiChatToolThemeChange)), AppText(nameof(AppStrings.AiChatToolNavigation))], answer.OfType<BitAiAgentStepStartedEvent>().Select(step => step.Title));
        Assert.AreEqual(Text(nameof(WorkbenchStrings.AiChatSampleAnswer)), string.Concat(answer.OfType<BitAiTextDeltaEvent>().Select(text => text.Delta)));

        string Text(string key) => WorkbenchStrings.ResourceManager.GetString(key, persian)!;
        string AppText(string key) => AppStrings.ResourceManager.GetString(key, persian)!;
    }

    [TestMethod]
    public async Task AVoiceCall_Should_SayThatItNeedsTheApp()
    {
        await using var view = View(plain);

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => view.Services.GetRequiredService<IChatbotController>().StartVoiceCall(new(), TestContext.CancellationToken));

        Assert.AreEqual(nameof(WorkbenchStrings.AiChatVoiceCallNote), refusal.Key);
    }

    private sealed class Hub(IStringLocalizer<WorkbenchStrings> localizer, IStringLocalizer<AppStrings> appLocalizer, BitAiApprovalBroker approvalBroker) : WorkbenchAiChatHub(localizer, appLocalizer, approvalBroker)
    {
        public IAsyncEnumerable<BitAiEvent> Ask(string question, CancellationToken cancellationToken, int? cultureId = null)
        {
            BitAiMessage message = new(BitAiRole.User);
            message.AddPart(new BitAiTextPart(question));

            return StreamAsync(new BitAiRequest([message]) { Options = new() { Extra = new Dictionary<string, object?> { [AiChatProtocol.CultureId] = cultureId?.ToString(CultureInfo.InvariantCulture) } } }, cancellationToken);
        }
    }
}
