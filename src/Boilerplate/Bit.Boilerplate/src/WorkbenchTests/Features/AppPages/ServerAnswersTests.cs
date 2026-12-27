//+:cnd:noEmit
using BunitContext = Bunit.BunitContext;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Boilerplate.Workbench.Components.Pages.AppPages;
using Boilerplate.Workbench.Components.Pages.AppPages.OAuth.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
using Boilerplate.Workbench.Components.Pages.Showcases.Theme;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;
using Boilerplate.LandingPage.Client.Infrastructure.Models;
using Boilerplate.LandingPage.Client.Infrastructure.Services;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif
//#if (module == "Admin")
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Workbench.Components.Pages.AppPages.Categories.Data;
//#endif
//#if (sample == true && offlineDb != true)
using Boilerplate.Shared.Features.Todo;
//#endif
//#if (signalR == true)
using Boilerplate.Shared.Features.Chatbot;
//#endif

namespace Boilerplate.WorkbenchTests.Features.AppPages;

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

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Review(WorkbenchOAuthController.TwoFactorCase));
        Assert.AreEqual(nameof(AppStrings.OAuthErrorTwoFactorRequired), refusal.Key);

        async Task<Boilerplate.Shared.Features.Identity.OAuth.Dtos.OAuthConsentDto> Review(string? appCase)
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

        Assert.IsNull(view.Services.GetRequiredService<Boilerplate.Client.Core.ClientCoreSettings>().GoogleClientId);
        Assert.AreEqual(SignInHost.NoOneTap, SignInHost.Pick(plain, SignInHost.OneTapSwitch));
    }
    //#if (multitenant == true)

    [TestMethod]
    public async Task ATenantThatIsLeft_Should_StayAsAnInvitationUntilThatIsDeclined()
    {
        await using var view = View(plain with { User = 2 });
        var user = view.Services.GetRequiredService<IUserController>();
        var before = await view.Services.GetRequiredService<ITenantController>().GetCurrentTenant(TestContext.CancellationToken);

        Assert.IsNotNull(before);

        await user.LeaveTenant(before.Id, TestContext.CancellationToken);

        Assert.AreEqual(TenantMembershipStatus.Invited, (await user.GetTenants(TestContext.CancellationToken)).Single(tenant => tenant.Id == before.Id).CurrentUserMembershipStatus);

        var next = await view.Services.GetRequiredService<ITenantController>().GetCurrentTenant(TestContext.CancellationToken);

        Assert.IsNotNull(next);
        Assert.AreNotEqual(before.Id, next.Id);

        await user.LeaveTenant(before.Id, TestContext.CancellationToken);

        Assert.DoesNotContain(before.Id, (await user.GetTenants(TestContext.CancellationToken)).Select(tenant => tenant.Id));
    }
    //#endif
    //#if (module == "Admin")

    [TestMethod]
    public async Task ACategoryWithProducts_Should_NotBeDeleted()
    {
        await using var view = View(plain);
        var categories = view.Services.GetRequiredService<ICategoryController>();
        var category = (await categories.Get(TestContext.CancellationToken)).First(category => category.ProductsCount > 0);

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => categories.Delete(category.Id, category.Version, TestContext.CancellationToken));

        Assert.AreEqual(nameof(AppStrings.CategoryNotEmpty), refusal.Key);
        Assert.Contains(category.Id, (await categories.Get(TestContext.CancellationToken)).Select(c => c.Id));
    }

    [TestMethod]
    public async Task ACategoryNameThatIsTaken_Should_BeRefusedOnItsField()
    {
        await using var view = View(plain);
        var categories = view.Services.GetRequiredService<ICategoryController>();
        var saved = await categories.Get(TestContext.CancellationToken);
        var taken = saved[0].Name;

        saved[1].Name = taken;

        foreach (var save in new[] { () => categories.Update(saved[1], TestContext.CancellationToken), () => categories.Create(new() { Name = taken }, TestContext.CancellationToken) })
        {
            var refusal = await Assert.ThrowsExactlyAsync<ResourceValidationException>(save);
            var field = refusal.Payload.Details.Single();

            Assert.AreEqual(nameof(CategoryDto.Name), field.Name);
            Assert.AreEqual(nameof(AppStrings.DuplicateCategoryName), field.Errors.Single().Key);
        }

        await categories.Update(saved[0], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ACategorySomeoneElseChanged_Should_BeRefusedUntilItIsReadAgain()
    {
        await using var view = View(plain.WithSwitch(WorkbenchCategoryController.AnswerSwitch, WorkbenchCategoryController.ChangedMeanwhile));
        var categories = view.Services.GetRequiredService<ICategoryController>();
        var created = await categories.Create(new() { Name = "Garden" }, TestContext.CancellationToken);

        foreach (var change in new Func<Task>[] { () => categories.Update(created, TestContext.CancellationToken), () => categories.Delete(created.Id, created.Version, TestContext.CancellationToken) })
        {
            Assert.AreEqual(nameof(AppStrings.UpdateConcurrencyException), (await Assert.ThrowsExactlyAsync<ConflictException>(change)).Key);
        }

        var updated = await categories.Update(await categories.Get(created.Id, TestContext.CancellationToken), TestContext.CancellationToken);
        await categories.Delete(updated.Id, updated.Version, TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ManyCategories_Should_FillPagesOfTheTable()
    {
        await using var view = View(plain.WithSwitch(WorkbenchSampleRows.AmountSwitch, WorkbenchSampleRows.Many));
        var categories = view.Services.GetRequiredService<ICategoryController>();

        var page = await categories.WithQuery(new ODataQuery { Top = 10, Skip = 990 }.ToString()).GetCategories(TestContext.CancellationToken);

        Assert.AreEqual(1000, page.TotalCount);
        Assert.HasCount(10, page.Items);
    }

    [TestMethod]
    public async Task TheFirstCategory_Should_BeInTheListThatWasEmpty()
    {
        await using var view = View(plain with { Data = WorkbenchDataState.Empty });
        var categories = view.Services.GetRequiredService<ICategoryController>();

        Assert.IsEmpty((await categories.GetCategories(TestContext.CancellationToken)).Items);

        var created = await categories.Create(new() { Name = "Garden" }, TestContext.CancellationToken);

        Assert.AreEqual(created.Id, (await categories.GetCategories(TestContext.CancellationToken)).Items.Single().Id);
    }
    //#endif
    //#if (sample == true && offlineDb != true)

    [TestMethod]
    public async Task ManyTodos_Should_HaveLongTitlesAmongThem()
    {
        await using var view = View(plain.WithSwitch(WorkbenchSampleRows.AmountSwitch, WorkbenchSampleRows.Many));

        var items = await view.Services.GetRequiredService<ITodoItemController>().Get(TestContext.CancellationToken);

        Assert.HasCount(1000, items);
        Assert.HasCount(100, items.Where(item => item.Title!.Length > 100));
    }

    [TestMethod]
    public async Task TheFirstTodo_Should_BeInTheListThatWasEmptyUnderTheIdThePageGaveIt()
    {
        await using var view = View(plain with { Data = WorkbenchDataState.Empty });
        var todos = view.Services.GetRequiredService<ITodoItemController>();
        var id = Guid.CreateVersion7().ToString();

        Assert.IsEmpty(await todos.Get(TestContext.CancellationToken));

        await todos.Create(new() { Id = id, Title = "Water the plants" }, TestContext.CancellationToken);

        Assert.AreEqual(id, (await todos.Get(TestContext.CancellationToken)).Single().Id);
    }
    //#endif

    [TestMethod]
    public async Task SomeoneWhoOnlyLooks_Should_HoldNoFeatureThatChangesAnything()
    {
        var mina = WorkbenchDemoUsers.All.Single(user => user.Role is WorkbenchDemoUsers.SupportRole);

        Assert.IsNotNull(mina.Features);
        Assert.Contains(AppFeatures.Management.Users_View, mina.Features);
        Assert.DoesNotContain(AppFeatures.Management.Users_Manage, mina.Features);
        //#if (multitenant == true)

        await using var view = View(plain with { User = WorkbenchDemoUsers.All.ToList().IndexOf(mina) });

        Assert.IsTrue((await view.Services.GetRequiredService<IUserController>().GetTenants(TestContext.CancellationToken)).All(tenant => tenant.CanCurrentUserEdit is false));
        //#endif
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
    public async Task TheSameEmailTwice_Should_BeOnTheWaitlistAlready()
    {
        await using var view = View(plain);
        var waitlist = view.Services.GetRequiredService<IWaitlistClient>();

        Assert.IsFalse((await waitlist.JoinAsync(Join("mina@example.com"), TestContext.CancellationToken)).AlreadyJoined);
        Assert.IsTrue((await waitlist.JoinAsync(Join("Mina@example.com"), TestContext.CancellationToken)).AlreadyJoined);

        static WaitlistJoinRequest Join(string email) => JsonSerializer.Deserialize<WaitlistJoinRequest>($$"""{"Email":"{{email}}","Site":"notch","Culture":"en"}""", JsonSerializerOptions.Web)!;
    }
    //#if (signalR == true)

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

    [TestMethod]
    public async Task AVoiceCall_Should_SayThatItNeedsTheApp()
    {
        await using var view = View(plain);

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => view.Services.GetRequiredService<IChatbotController>().StartVoiceCall(new(), TestContext.CancellationToken));

        Assert.AreEqual(nameof(WorkbenchStrings.AiChatVoiceCallNote), refusal.Key);
    }

    private sealed class Hub(IStringLocalizer<WorkbenchStrings> localizer, IStringLocalizer<AppStrings> appLocalizer, BitAiApprovalBroker approvalBroker) : WorkbenchAiChatHub(localizer, appLocalizer, approvalBroker)
    {
        public IAsyncEnumerable<BitAiEvent> Ask(string question, CancellationToken cancellationToken)
        {
            BitAiMessage message = new(BitAiRole.User);
            message.AddPart(new BitAiTextPart(question));

            return StreamAsync(new BitAiRequest([message]), cancellationToken);
        }
    }
    //#endif
}
