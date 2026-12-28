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
using System.Reflection;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Workbench.Components.Chrome;
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif
//#if (module == "Admin")
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Workbench.Components.Pages.AppPages.Categories.Data;
//#endif
//#if (module == "Sales")
using System.ComponentModel.DataAnnotations;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;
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

        Assert.IsFalse(known.ElevatedAccessRequired);
        Assert.IsTrue((await Review(WorkbenchOAuthController.DevMcpCase)).ElevatedAccessRequired);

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

    [TestMethod]
    [DataRow(null, 4, true)]
    [DataRow(TenantSamples.InvitedCase, 1, false)]
    [DataRow(TenantSamples.NoneCase, 0, false)]
    [DataRow(TenantSamples.ManyCase, 8, true)]
    public async Task ThePickedTenants_Should_BeTheUsersAndDecideWhetherTheSessionIsInOne(string? tenantsCase, int expectedCount, bool isInATenant)
    {
        await using var view = View((plain with { User = 2 }).WithSwitch(TenantSamples.Switch, tenantsCase));
        var tenants = await view.Services.GetRequiredService<IUserController>().GetTenants(TestContext.CancellationToken);
        var current = await view.Services.GetRequiredService<ITenantController>().GetCurrentTenant(TestContext.CancellationToken);

        Assert.HasCount(expectedCount, tenants);
        Assert.AreAllDistinct(tenants.Select(tenant => tenant.Name).ToArray());
        Assert.AreEqual(isInATenant, current is not null);
    }

    [TestMethod]
    public async Task ManyTenants_Should_HoldTheLongestNameAndTheLongestTitle()
    {
        await using var view = View((plain with { User = 2 }).WithSwitch(TenantSamples.Switch, TenantSamples.ManyCase));
        var tenants = await view.Services.GetRequiredService<IUserController>().GetTenants(TestContext.CancellationToken);

        Assert.AreEqual(LongestOf(nameof(TenantDto.Name)), tenants.Max(tenant => tenant.Name!.Length));
        Assert.AreEqual(LongestOf(nameof(TenantDto.Title)), tenants.Max(tenant => tenant.Title?.Length));

        static int LongestOf(string property) => typeof(TenantDto).GetProperty(property)!.GetCustomAttribute<MaxLengthAttribute>()!.Length;
    }

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    public async Task AUserWithoutATenant_Should_HoldAGroupAndItsFeaturesOnlyAsAGlobalAdmin(int user, bool expected)
    {
        await using var view = View((plain with { User = user }).WithSwitch(TenantSamples.Switch, TenantSamples.NoneCase));
        var claims = (await view.Services.GetRequiredService<AuthenticationStateProvider>().GetAuthenticationStateAsync()).User.Claims.Select(claim => claim.Type).ToArray();

        Assert.Contains(AppClaimTypes.SESSION_ID, claims);
        Assert.DoesNotContain(AppClaimTypes.TENANT_ID, claims);
        Assert.AreEqual(expected, claims.Contains(ClaimTypes.Role));
        Assert.AreEqual(expected, claims.Contains(AppClaimTypes.FEATURES));
    }

    [TestMethod]
    public async Task TheUsersTenants_Should_ComeByNameWithoutTheOnesTurnedOff()
    {
        await using var view = View(plain with { User = 2 });
        var user = view.Services.GetRequiredService<IUserController>();
        var before = await user.GetTenants(TestContext.CancellationToken);
        var turnedOff = before.Single(tenant => tenant.Name == "hoorn-shop");

        turnedOff.IsActive = false;
        await view.Services.GetRequiredService<ITenantManagementController>().Update(turnedOff, TestContext.CancellationToken);

        var after = await user.GetTenants(TestContext.CancellationToken);

        Assert.AreSequenceEqual(before.Select(tenant => tenant.Name).Order(StringComparer.Ordinal), before.Select(tenant => tenant.Name));
        Assert.AreSequenceEqual(before.Where(tenant => tenant.Id != turnedOff.Id).Select(tenant => tenant.Name), after.Select(tenant => tenant.Name));
    }

    [TestMethod]
    [DataRow(0, TenantMembershipStatus.None, TenantMembershipStatus.None)]
    [DataRow(2, TenantMembershipStatus.Invited, TenantMembershipStatus.Disabled)]
    public async Task ATenantTheUserIsNoMemberOf_Should_BeListedAsTheServerDoes(int user, TenantMembershipStatus inviting, TenantMembershipStatus disabling)
    {
        await using var view = View(plain with { User = user });
        var tenants = await view.Services.GetRequiredService<IUserController>().GetTenants(TestContext.CancellationToken);

        Assert.AreEqual(inviting, tenants.Single(tenant => tenant.Id == TenantSamples.InvitingTenantId).CurrentUserMembershipStatus);
        Assert.AreEqual(disabling, tenants.Single(tenant => tenant.Name == "hoorn-shop").CurrentUserMembershipStatus);
    }

    [TestMethod]
    public async Task ATakenTenantName_Should_BeRefused()
    {
        await using var view = View(plain);
        var controller = view.Services.GetRequiredService<ITenantController>();
        var current = await controller.GetCurrentTenant(TestContext.CancellationToken);

        Assert.IsNotNull(current);

        // Saved under its own name.
        current = await controller.Update(current, TestContext.CancellationToken);
        current.Name = "hoorn-shop";

        foreach (var save in new[] { controller.Create(new() { Name = "hoorn-shop" }, TestContext.CancellationToken), controller.Update(current, TestContext.CancellationToken) })
        {
            var refusal = await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => save);
            var detail = refusal.Payload.Details.Single();

            Assert.AreEqual(nameof(TenantDto.Name), detail.Name);
            Assert.AreEqual(nameof(AppStrings.DuplicateTenantName), detail.Errors.Single().Key);
        }
    }

    [TestMethod]
    public async Task AVisitor_Should_SeeTheBrandOfTheTenantTheViewWasIn()
    {
        await using var view = View(plain);
        view.Services.GetRequiredService<ChromeStore>().SwitchTenant(nameof(WorkbenchStrings.DemoTenantSummit));

        var controller = view.Services.GetRequiredService<ITenantController>();
        var signedIn = await controller.GetProfile(TestContext.CancellationToken);

        view.Services.GetRequiredService<WorkbenchScenarioState>().Set(plain with { Auth = WorkbenchAuthState.SignedOut });
        var visitor = await controller.GetProfile(TestContext.CancellationToken);

        Assert.IsNotNull(signedIn.AccentColor);
        Assert.AreEqual(signedIn.Id, visitor.Id);
        Assert.AreEqual(signedIn.LogoId, visitor.LogoId);
        Assert.AreEqual(signedIn.AccentColor, visitor.AccentColor);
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
    //#if (module == "Sales")

    [TestMethod]
    public async Task TheStoresFeaturedProductsItsListAndTheNextPage_Should_EachFailOnceInError()
    {
        await using var view = View(plain with { Data = WorkbenchDataState.Error });
        var store = view.Services.GetRequiredService<IProductViewController>();

        foreach (var query in new ODataQuery[] { new() { OrderBy = $"{nameof(ProductDto.IsFeatured)} desc", Top = 5 }, new() { Top = 12, Skip = 0 }, new() { Top = 12, Skip = 12 } })
        {
            await Assert.ThrowsExactlyAsync<TransientException>(() => store.WithQuery(query.ToString()).Get(TestContext.CancellationToken));
            Assert.IsNotEmpty(await store.WithQuery(query.ToString()).Get(TestContext.CancellationToken));
        }
    }

    /// <summary>What a real store can show: a product with a part missing, and a list whose categories didn't come.</summary>
    [TestMethod]
    public async Task TheStoreInMixed_Should_MissAPartOfThePageOnly()
    {
        await using var productPage = View(plain with { Data = WorkbenchDataState.Mixed });
        var product = productPage.Services.GetRequiredService<IProductViewController>();

        Assert.AreEqual(1, (await product.Get(1, TestContext.CancellationToken)).ShortId);
        await Assert.ThrowsExactlyAsync<TransientException>(() => product.GetSimilar(1, TestContext.CancellationToken));

        await using var homePage = View(plain with { Data = WorkbenchDataState.Mixed });
        var home = homePage.Services.GetRequiredService<IProductViewController>();

        await Assert.ThrowsExactlyAsync<TransientException>(() => home.WithQuery(new ODataQuery { OrderBy = $"{nameof(ProductDto.IsFeatured)} desc" }.ToString()).Get(TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<TransientException>(() => home.GetCategories(TestContext.CancellationToken));
        Assert.IsNotEmpty(await home.WithQuery(new ODataQuery { Top = 12 }.ToString()).Get(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AStoreWithTwoProducts_Should_ListTheirCategoriesOnly()
    {
        await using var view = View(plain.WithSwitch(StoreSwitches.Amount, "2"));
        var store = view.Services.GetRequiredService<IProductViewController>();

        var products = await store.Get(TestContext.CancellationToken);
        var categories = await store.GetCategories(TestContext.CancellationToken);

        Assert.HasCount(2, products);
        Assert.AreEquivalent(products.Select(product => product.CategoryName), categories.Select(category => category.Name));
        Assert.AreEqual(2, categories.Sum(category => category.ProductsCount));
    }

    [TestMethod]
    public async Task LongTexts_Should_ReachTheLimitsAndStayValid()
    {
        await using var view = View(plain.WithSwitch(StoreSwitches.Texts, StoreSwitches.LongTexts));
        var store = view.Services.GetRequiredService<IProductViewController>();

        var products = await store.Get(TestContext.CancellationToken);
        var categories = await store.GetCategories(TestContext.CancellationToken);
        var reviews = (await store.GetReviews(1, TestContext.CancellationToken)).Items;

        foreach (var dto in products.Cast<object>().Concat(categories).Concat(reviews))
        {
            Validator.ValidateObject(dto, new(dto), validateAllProperties: true);
        }

        // A limit can fall on a space, which a text doesn't end with.
        Assert.IsGreaterThanOrEqualTo(63, products.Min(product => product.Name!.Length));
        Assert.IsGreaterThanOrEqualTo(159, products.Min(product => product.Summary!.Length));
        Assert.IsGreaterThanOrEqualTo(63, categories.Min(category => category.Name!.Length));
        Assert.IsGreaterThanOrEqualTo(999, reviews.Max(review => review.Text!.Length));
        Assert.IsNotEmpty(await store.GetSiblings(1, TestContext.CancellationToken));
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
    //#endif
}
