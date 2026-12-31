//+:cnd:noEmit
using Bunit;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Pages.Management;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>What the Users page asks before it changes somebody, whom it changes, and what it says when something is missing.</summary>
[TestClass, TestCategory("FastTest")]
public class UsersPageTests
{
    //#if (multitenant == true)
    [TestMethod]
    public async Task DeletingAsATenantsAdmin_Should_SayThatTheyLeaveOnlyThisTenant()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.TenantAdmin);
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.Button(AppStrings.Delete)!.ClickAsync(new());

        Assert.Contains(string.Format(AppStrings.DeleteUserInTenantConfirmMessage, "Daan"), page.Question!.TextContent);
    }
    //#endif

    [TestMethod]
    public async Task DeletingAsAGlobalAdmin_Should_SayThatTheAccountIsErased()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.Button(AppStrings.Delete)!.ClickAsync(new());

        Assert.Contains(string.Format(AppStrings.DeleteUserConfirmMessage, "Daan"), page.Question!.TextContent);
    }

    /// <summary>The server refuses both, whoever asks.</summary>
    [TestMethod]
    public async Task OnesOwnRow_Should_NotOfferToDisableOrDeleteIt()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();

        await page.Pick("Sara");

        Assert.IsNull(page.Button(AppStrings.Disable), "One can disable oneself.");
        Assert.IsNull(page.Button(AppStrings.Delete), "One can delete oneself.");

        await page.Pick("Daan");

        Assert.IsNotNull(page.Button(AppStrings.Disable));
        Assert.IsNotNull(page.Button(AppStrings.Delete));
    }

    /// <summary>Another user picked before the answer comes keeps what they have, and the one asked about gets the change.</summary>
    [TestMethod]
    public async Task AnAnswerAfterAnotherUserIsPicked_Should_LeaveThatUserAlone()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        TaskCompletionSource adding = new();
        A.CallTo(() => pages.Users.AddClaims(A<Guid>._, A<List<ClaimDto>>._, A<CancellationToken>._)).Returns(adding.Task);
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.Features);
        var granting = page.Feature(AppStrings.FeatureAuditView).ClickAsync(new());

        await page.Pick("Sofia");
        await page.OpenTab(AppStrings.Features);
        await page.InvokeAsync(adding.SetResult);
        await granting;
        page.Render();

        Assert.IsFalse(page.Feature(AppStrings.FeatureAuditView).HasAttribute("checked"), "The other user seems to have the feature now.");
    }

    /// <summary>The step that confirms it's you can take a while, during which the page stays usable.</summary>
    [TestMethod]
    public async Task ConfirmingAfterAnotherUserIsPicked_Should_ChangeTheOneAskedAbout()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        TaskCompletionSource removing = new();
        A.CallTo(() => pages.Users.RevokeAllUserSessions(A<Guid>._, A<CancellationToken>._)).Returns(removing.Task);
        A.CallTo(() => pages.Users.GetUserSessions(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<List<UserSessionDto>>([new() { Id = Guid.NewGuid(), DeviceInfo = "Chrome on Windows" }]));
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.SessionsTitle);
        await page.Button(AppStrings.RevokeAllSessions)!.ClickAsync(new());
        var answering = page.Answer(AppStrings.RevokeAllSessions);
        await page.Pick("Sofia");
        Fake.ClearRecordedCalls(pages.Users);
        await page.InvokeAsync(removing.SetResult);
        await answering;

        A.CallTo(() => pages.Users.GetUserSessions(pages.People[2].Id, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [TestMethod]
    public async Task SessionsThatCantBeRead_Should_OfferToTryAgain()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Users.GetUserSessions(A<Guid>._, A<CancellationToken>._)).ThrowsAsync(new TransientException("offline")).Once();
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.SessionsTitle);

        Assert.DoesNotContain(AppStrings.NoUserSessionMessage, page.Text, "They seem to have no session.");
        Assert.Contains(AppStrings.LoadFailed, page.Text);

        await page.Button(AppStrings.TryAgain)!.ClickAsync(new());

        Assert.Contains(AppStrings.NoUserSessionMessage, page.Text);
    }

    [TestMethod]
    public async Task FeaturesThatCantBeRead_Should_OfferToTryAgain()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Users.GetClaims(A<Guid>._, A<CancellationToken>._)).ThrowsAsync(new TransientException("offline")).Once();
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        Assert.Contains(AppStrings.LoadFailed, page.Text, "The profile still waits for their groups.");

        foreach (var tab in new[] { AppStrings.Quota, AppStrings.Features })
        {
            await page.OpenTab(tab);
            Assert.Contains(AppStrings.LoadFailed, page.Text, $"The {tab} tab shows the user without any.");
        }

        await page.Button(AppStrings.TryAgain)!.ClickAsync(new());

        Assert.IsFalse(page.Feature(AppStrings.FeatureAuditView).HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task AFeatureInsideAnother_Should_ShowAsGranted()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Users.GetClaims(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<UserClaimsDto>(new() { Claims = [ManagementPagesContext.Feature(AppFeatures.Management.Users_Manage)] }));
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.Features);

        Assert.IsTrue(page.Feature(AppStrings.FeatureUsersView).HasAttribute("checked"), "Whoever manages users seems not to see them.");
        Assert.IsTrue(page.Feature(AppStrings.FeatureUsersView).HasAttribute("disabled"), "It could be taken away without its other half.");
        Assert.Contains(string.Format(AppStrings.IncludedInFeature, AppStrings.FeatureUsersManage), page.Text);
        Assert.Contains(string.Format(AppStrings.FeaturesGrantedCount, 2, AppFeatures.GetGlobalAdminFeatures().Length), page.Text);
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task FeaturesTheReaderLacks_Should_BeNamed()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.TenantAdmin);
        A.CallTo(() => pages.Users.GetClaims(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<UserClaimsDto>(new()
        {
            Claims = [ManagementPagesContext.Feature(AppFeatures.System.Jobs_Manage), ManagementPagesContext.Feature("no longer in the app")]
        }));
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.Features);

        Assert.Contains(string.Format(AppStrings.FeaturesYouLack, AppStrings.FeatureJobsManage), page.Text);
    }

    /// <summary>The server gives them nothing there, so the tab says why instead of offering it.</summary>
    [TestMethod]
    public async Task SomeoneOfAnotherTenant_Should_BeSaidNotToBeInThisOne()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Users.GetClaims(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<UserClaimsDto>(new() { IsInTenant = false }));
        var page = pages.Render<UsersPage>(parameters => parameters.AddCascadingValue(new Boilerplate.Shared.Features.Tenants.Dtos.TenantDto { Id = ManagementPagesContext.TenantId, Name = "contoso", Title = "Contoso" }));

        await page.Pick("Daan");
        await page.OpenTab(AppStrings.Features);

        Assert.Contains(string.Format(AppStrings.UserNotInTenant, "Daan", "Contoso"), page.Text);
        Assert.IsEmpty(page.FindAll(".features-editor"), "Features are still offered.");
    }
    //#endif

    [TestMethod]
    public async Task RefreshingAUser_Should_ReadTheirProfileAgain()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");

        pages.People[1] = new() { Id = pages.People[1].Id, FullName = "Daan de Vries", Email = "daan@example.com", DisabledOn = DateTimeOffset.UtcNow };
        await page.Button(AppStrings.RefreshSelectedUserTitle)!.ClickAsync(new());

        Assert.Contains("Daan de Vries", page.Find(".details-persona").TextContent);
        Assert.Contains(AppStrings.AccountDisabled, page.Text);
    }

    /// <summary>Neither is what the page is opened for.</summary>
    [TestMethod]
    public async Task WithoutTheOnlineCountAndTheDefaults_Should_StillShowTheUsers()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Users.GetOnlineUsersCount(A<CancellationToken>._)).ThrowsAsync(new TransientException("offline"));
        A.CallTo(() => pages.Roles.GetQuotaDefaults(A<CancellationToken>._)).ThrowsAsync(new TransientException("offline")).Once();
        var page = pages.Render<UsersPage>();

        await page.Pick("Daan");
        Assert.IsEmpty(pages.Snacks);

        // Asked for again with the list, so the numbers' own defaults come back.
        await page.Button(AppStrings.Refresh)!.ClickAsync(new());
        await page.Pick("Daan");
        await page.OpenTab(AppStrings.Quota);

        Assert.IsNotEmpty(page.FindAll($"input[placeholder='{string.Format(AppStrings.QuotaDefaultPlaceholder, 3)}']"));
    }

    [TestMethod]
    public async Task AUserOpenedAndClosed_Should_StayInTheAddressWhileOpen()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();
        var navigation = pages.Services.GetRequiredService<NavigationManager>();

        await page.Pick("Daan");
        Assert.Contains($"id={pages.People[1].Id}", navigation.Uri);

        await page.Button(AppStrings.Users)!.ClickAsync(new());
        Assert.IsEmpty(page.FindAll(".details-persona"));
        Assert.DoesNotContain("id=", navigation.Uri);
    }

    /// <summary>Moving through the list with the keys only moves; each row opened reads their sessions and rights.</summary>
    [TestMethod]
    public async Task ARowThatGetsTheFocus_Should_OpenOnlyOnceItIsPressed()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(page.Row("Daan")));

        Assert.IsFalse(page.Row("Daan")!.HasAttribute("blazor:onfocus"), "A row opens as the keys pass it.");

        await page.Row("Daan")!.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
        Assert.IsEmpty(page.FindAll(".details-persona"));

        await page.Row("Daan")!.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        Assert.IsNotEmpty(page.FindAll(".details-persona"));
    }

    [TestMethod]
    public async Task AUserOpenedByALink_Should_ShowAChangeOnTheirRowToo()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<UsersPage>();
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(page.Row("Daan")));

        await page.InvokeAsync(() => pages.Services.GetRequiredService<NavigationManager>().NavigateTo($"?id={pages.People[1].Id}"));
        await page.WaitForAssertionAsync(() => Assert.IsNotEmpty(page.FindAll(".details-persona")));

        await page.Button(AppStrings.Disable)!.ClickAsync(new());
        await page.Answer(AppStrings.Disable);

        Assert.Contains(AppStrings.Disabled, page.Row("Daan")!.TextContent);
    }

    [TestMethod]
    public async Task AnAddressThatNamesATab_Should_OpenOnIt()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        pages.Services.GetRequiredService<NavigationManager>().NavigateTo($"?id={pages.People[1].Id}&tab=features");

        var page = pages.Render<UsersPage>();

        await page.WaitForAssertionAsync(() => Assert.Contains(AppStrings.Features, page.Find("[role=tab][aria-selected=true]").TextContent));
    }
}
