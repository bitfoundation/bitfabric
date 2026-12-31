//+:cnd:noEmit
using Bunit;
using Bit.BlazorUI;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Pages.Management;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>What the User groups page asks before it changes a group, which group it changes, and what it says when something is refused.</summary>
[TestClass, TestCategory("FastTest")]
public class RolesPageTests
{
    //#if (notification == true || signalR == true)
    [TestMethod]
    public async Task AMessageTypedForOneGroup_Should_NotWaitInAnother()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.OpenTab(AppStrings.Notify);
        await page.Find("textarea").InputAsync(new() { Value = "Only for support" });

        await page.Pick("editors");
        await page.OpenTab(AppStrings.Notify);

        Assert.IsTrue(string.IsNullOrEmpty(page.Find("textarea").GetAttribute("value")), "It would go to the other group.");
    }

    [TestMethod]
    public async Task ASentNotification_Should_BeSaidSo()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.OpenTab(AppStrings.Notify);

        await page.InvokeAsync(() => page.FindComponents<BitTextField>().Single(field => field.Instance.Label == AppStrings.RoleNotificationLabel).Instance.ValueChanged.InvokeAsync("The shop closes early."));
        await page.Button(AppStrings.SendRoleNotification)!.ClickAsync(new());

        A.CallTo(() => pages.Roles.SendNotification(A<SendNotificationToRoleDto>.That.Matches(dto => dto.Message == "The shop closes early."), A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.AreEqual(AppStrings.RoleNotificationSent, pages.Snacks.SingleOrDefault());
    }
    //#endif

    [TestMethod]
    public async Task AnAnswerAfterAnotherGroupIsPicked_Should_LeaveThatGroupAlone()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        TaskCompletionSource adding = new();
        A.CallTo(() => pages.Roles.AddClaims(A<Guid>._, A<List<ClaimDto>>._, A<CancellationToken>._)).Returns(adding.Task);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.OpenTab(AppStrings.Features);
        var granting = page.Feature(AppStrings.FeatureAuditView).ClickAsync(new());

        await page.Pick("editors");
        await page.OpenTab(AppStrings.Features);
        await page.InvokeAsync(adding.SetResult);
        await granting;
        page.Render();

        Assert.IsFalse(page.Feature(AppStrings.FeatureAuditView).HasAttribute("checked"), "The other group seems to give the feature now.");
    }

    [TestMethod]
    public async Task ANameSavedAfterAnotherGroupIsPicked_Should_StayWithItsGroup()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        TaskCompletionSource<RoleDto> saving = new();
        A.CallTo(() => pages.Roles.Update(A<RoleDto>._, A<CancellationToken>._)).Returns(saving.Task);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.Button(AppStrings.Rename)!.ClickAsync(new());
        await page.TypeName("helpdesk");
        var answering = page.Answer(AppStrings.Save);

        await page.Pick("editors");
        await page.InvokeAsync(() => saving.SetResult(new() { Id = pages.Groups[1].Id, Name = "helpdesk" }));
        await answering;

        Assert.Contains("editors", page.Find(".details-persona").TextContent);
    }

    [TestMethod]
    public async Task DeletingAGroup_Should_SayWhatItsMembersLose()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.Button(AppStrings.Delete)!.ClickAsync(new());

        Assert.Contains(string.Format(AppStrings.DeleteUserGroupConfirmMessage, "support"), page.Question!.TextContent);
    }

    /// <summary>The server refuses to empty it, so nothing offers it.</summary>
    [TestMethod]
    public async Task TheGlobalAdminsGroup_Should_NotOfferToRemoveEveryone()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        Assert.IsNotNull(page.Button(AppStrings.RemoveRoleFromAllUsers));

        await page.Pick(AppRoles.GlobalAdmin);
        Assert.IsNull(page.Button(AppStrings.RemoveRoleFromAllUsers));
        Assert.Contains(AppStrings.GlobalAdminUserGroupHint, page.Text);

        await page.OpenTab(AppStrings.Quota);
        Assert.Contains(AppStrings.AdminUserGroupFeaturesHint, page.Text, "The numbers can't be changed, and nothing says why.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ARefusedName_Should_SayWhyUnderTheFieldAndKeepWhatWasTyped(bool isBuiltIn)
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var reason = string.Format(isBuiltIn ? AppStrings.CanNotChangeBuiltInRole : AppStrings.DuplicateRoleName, "support");
        A.CallTo(() => pages.Roles.Create(A<RoleDto>._, A<CancellationToken>._)).ThrowsAsync(isBuiltIn
            ? new BadRequestException(reason)
            : new ResourceValidationException(new LocalizedString(nameof(AppStrings.DuplicateRoleName), reason)));
        var page = pages.Render<RolesPage>();
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(page.Row("support")));

        await page.Button(AppStrings.AddRole)!.ClickAsync(new());
        await page.TypeName("support");
        await page.Answer(AppStrings.Create);

        Assert.IsNotNull(page.Question, "The dialog closed, with the name that was typed.");
        Assert.Contains(reason, page.Question!.TextContent);
        Assert.AreEqual("support", page.Question!.QuerySelector("input")!.GetAttribute("value"));
        Assert.IsEmpty(pages.Snacks);

        // The reason goes as soon as another name is typed.
        await page.TypeName("support 2");
        Assert.DoesNotContain(reason, page.Question!.TextContent);
    }

    /// <summary>The field to fill in gets the focus, not the button that closes it.</summary>
    [TestMethod]
    public async Task ADialogThatAsksForAName_Should_FocusItsField()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        foreach (var title in new[] { AppStrings.AddRole, AppStrings.EditRole })
        {
            Assert.AreEqual("input", page.FindComponents<BitDialog>().Single(dialog => dialog.Instance.Title == title).Instance.AutoFocusSelector, title);
        }
    }

    [TestMethod]
    public async Task ClaimsThatCantBeRead_Should_OfferToTryAgain()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        A.CallTo(() => pages.Roles.GetClaims(A<Guid>._, A<CancellationToken>._)).ThrowsAsync(new TransientException("offline")).Once();
        var page = pages.Render<RolesPage>();

        await page.Pick("support");

        foreach (var tab in new[] { AppStrings.Quota, AppStrings.Features })
        {
            await page.OpenTab(tab);
            Assert.Contains(AppStrings.LoadFailed, page.Text, $"The {tab} tab shows the group without any.");
        }

        await page.Button(AppStrings.TryAgain)!.ClickAsync(new());

        Assert.IsFalse(page.Feature(AppStrings.FeatureAuditView).HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task ARowPickedAgain_Should_ReadNothingAgain()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.Pick("support");

        A.CallTo(() => pages.Roles.GetClaims(A<Guid>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();

        await page.Button(AppStrings.RefreshSelectedUserGroupTitle)!.ClickAsync(new());

        A.CallTo(() => pages.Roles.GetClaims(A<Guid>._, A<CancellationToken>._)).MustHaveHappenedTwiceExactly();
    }

    [TestMethod]
    public async Task SomeoneAdded_Should_BeSaidSoOnTheirButton()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        var page = pages.Render<RolesPage>();

        await page.Pick("support");
        await page.Button(AppStrings.AddMembers)!.ClickAsync(new());
        await page.WaitForAssertionAsync(() => Assert.IsNotNull(page.Button(string.Format(AppStrings.AddUserToGroupTitle, "Daan"))));
        await page.Button(string.Format(AppStrings.AddUserToGroupTitle, "Daan"))!.ClickAsync(new());

        Assert.IsNotNull(page.Button(string.Format(AppStrings.UserAddedToGroupTitle, "Daan")), "It still offers to add them.");
    }

    [TestMethod]
    public async Task AnAddressThatNamesATab_Should_OpenOnIt()
    {
        await using var pages = await ManagementPagesContext.SignedInAs(AppRoles.GlobalAdmin);
        pages.Services.GetRequiredService<NavigationManager>().NavigateTo($"?id={pages.Groups[1].Id}&tab=features");

        var page = pages.Render<RolesPage>();

        await page.WaitForAssertionAsync(() => Assert.Contains(AppStrings.Features, page.Find("[role=tab][aria-selected=true]").TextContent));
    }
}
