//+:cnd:noEmit
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Settings page's Sessions section on the stand-in's sample account: the current session, the other devices, the applications apart from them, and revoking either.</summary>
[TestClass, TestCategory("UITest")]
public class SessionsSectionUITests : SettingsPageTest
{
    private ILocator Sessions => Section(AppStrings.SessionsTitle);

    private ILocator OtherSessions => Sessions.GetByRole(AriaRole.List, new() { Name = AppStrings.OtherSessions, Exact = true }).GetByRole(AriaRole.Listitem);

    private ILocator Applications => Sessions.GetByRole(AriaRole.List, new() { Name = AppStrings.OAuthSessionsTitle, Exact = true }).GetByRole(AriaRole.Listitem);

    private ILocator RevokeAccess => Sessions.GetByRole(AriaRole.Button, new() { Name = AppStrings.OAuthClientRevokeAccess, Exact = true });

    private ILocator RevokeAccessDialog => View().GetByRole(AriaRole.Dialog, new() { Name = AppStrings.OAuthClientRevokeAccess, Exact = true });

    /// <summary>The sample account's devices other than the current one, apart from the applications it authorized.</summary>
    private static readonly (Guid Id, string Address)[] otherDevices = [.. SettingsSampleAccount.Sample(0, string.Empty, DateTimeOffset.UtcNow).Sessions
        .Where(session => session.Id != WorkbenchClaims.CurrentSessionId && session.OAuthClientId is null)
        .Select(session => (session.Id, session.Address!))];

    [TestMethod]
    public async Task Revoking_Should_RemoveTheSessionAndStayAfterAReload()
    {
        await OpenSection(AppStrings.SessionsTitle);

        await Expect(Sessions.GetByText(AppStrings.CurrentSession, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(OtherSessions).ToHaveCountAsync(otherDevices.Length);

        var (revokedId, revokedAddress) = otherDevices[0];
        var revoked = OtherSessions.Filter(new() { HasText = revokedAddress });

        await Press(revoked.GetByRole(AriaRole.Button, new() { Name = AppStrings.RevokeSessionTitle, Exact = true }));

        await Expect(Snack(AppStrings.RemoveSessionSuccessMessage)).ToBeVisibleAsync();
        await Expect(revoked).ToHaveCountAsync(0);
        await Expect(OtherSessions).ToHaveCountAsync(otherDevices.Length - 1);

        await WaitUntilSaved(state => state.Contains(otherDevices[^1].Id.ToString(), StringComparison.Ordinal) && state.Contains(revokedId.ToString(), StringComparison.Ordinal) is false);
        await ReloadTheView();

        await Expect(OtherSessions).ToHaveCountAsync(otherDevices.Length - 1);
        await Expect(revoked).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task SigningOutOfAllOtherDevices_Should_AskFirstAndKeepTheApplications()
    {
        await OpenSection(AppStrings.SessionsTitle);

        var signOutOfOthers = Sessions.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOutOfOtherDevices, Exact = true });
        var dialog = View().GetByRole(AriaRole.Dialog, new() { Name = AppStrings.SignOutOfOtherDevices, Exact = true });

        await Press(signOutOfOthers);
        await Expect(dialog.GetByText(AppStrings.SignOutOfOtherDevicesConfirmMessage, new() { Exact = true })).ToBeVisibleAsync();
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }));
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(OtherSessions).ToHaveCountAsync(otherDevices.Length);

        await Press(signOutOfOthers);
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }));

        await Expect(OtherSessions).ToHaveCountAsync(0);
        await Expect(signOutOfOthers).ToHaveCountAsync(0);
        await Expect(Sessions.GetByText(AppStrings.CurrentSession, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Applications).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task RevokingAnApplication_Should_AskFirst()
    {
        await OpenSection(AppStrings.SessionsTitle);

        await Press(RevokeAccess);
        await Press(RevokeAccessDialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }));

        await Expect(RevokeAccessDialog).ToHaveCountAsync(0);
        await Expect(Applications).ToHaveCountAsync(1);

        await Press(RevokeAccess);
        await Press(RevokeAccessDialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.OAuthClientRevokeAccess, Exact = true }));

        await Expect(Snack(AppStrings.RemoveSessionSuccessMessage)).ToBeVisibleAsync();
        await Expect(Applications).ToHaveCountAsync(0);
        await Expect(OtherSessions).ToHaveCountAsync(otherDevices.Length);
    }
}
