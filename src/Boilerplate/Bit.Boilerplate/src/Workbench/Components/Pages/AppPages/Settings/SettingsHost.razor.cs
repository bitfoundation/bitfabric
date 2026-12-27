using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Settings;

/// <summary>
/// Hosts the app's settings page on the view's sample account (See SettingsSampleAccount), opened on the section the
/// Section switch picks. It does what the app's MainLayout does for the page: loads the signed-in user, hands it down, and
/// follows the page's PROFILE_UPDATED. A link of the page to one of its own sections, such as the privacy section's to the
/// account settings, opens that section here. When the app signs the device out, as it does after the account is deleted,
/// the view's sign-in follows, and the not-authorized page shows.
/// </summary>
public partial class SettingsHost
{
    public const string SectionSwitch = "section";

    [AutoInject] private IUserController userController = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private ClientExceptionHandlerBase exceptionHandler = default!;
    [AutoInject] private WorkbenchScenarioSignOut signOut = default!;
    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    private UserDto? currentUser;
    private Func<Task>? retryCurrentUser;
    private Action? unsubscribe;
    private IDisposable? linkHandler;

    /// <summary>The section the page opens on, as the app's address names it (PageUrls.SettingsSections): the one picked, or the one another switch shows in; Profile by default.</summary>
    private string Section => Scenario.GetSwitch(SectionSwitch)
        ?? (Scenario.GetSwitch(SettingsSampleAccount.TwoFactorSwitch) is not null ? PageUrls.SettingsSections.Tfa
          : Scenario.GetSwitch(SettingsSampleAccount.PasskeySwitch) is not null ? PageUrls.SettingsSections.Account
          : Scenario.GetSwitch(WorkbenchElevation.Switch) is not null ? PageUrls.SettingsSections.Sessions
          : PageUrls.SettingsSections.Profile);

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        signOut.SignedOut += OnSignedOut;
        linkHandler = appLinks.Add(FollowSettingsLink);
        unsubscribe = pubSubService.Subscribe(ClientAppMessages.PROFILE_UPDATED, async payload =>
        {
            if (payload is not UserDto updated || updated.Id != currentUser?.Id)
                return;

            currentUser = updated;
            await InvokeAsync(StateHasChanged);
        });

        await LoadCurrentUser();
    }

    private async Task LoadCurrentUser()
    {
        try
        {
            currentUser = await userController.GetCurrentUser(CurrentCancellationToken);
            retryCurrentUser = null;
        }
        catch (KnownException exception)
        {
            // As MainLayout's: the error is shown, and the page goes on without the user.
            retryCurrentUser = LoadCurrentUser;
            exceptionHandler.Handle(exception);
        }

        StateHasChanged();
    }

    /// <summary>A link to the settings page or one of its sections opens that section here, as the app's router would.</summary>
    private Func<Task>? FollowSettingsLink(Uri target)
    {
        var path = target.GetPath().TrimEnd('/');

        if (path.StartsWith(PageUrls.Settings, StringComparison.OrdinalIgnoreCase) is false)
            return null;

        var section = path[PageUrls.Settings.Length..].Trim('/');

        if (section.Contains('/'))
            return null;

        return async () =>
        {
            await ReportScenario(Scenario.WithSwitch(SectionSwitch, section.Length is 0 ? null : section.ToLowerInvariant()));
            StateHasChanged();
        };
    }

    private Task OnSignedOut(WorkbenchScenario signedOut) => InvokeAsync(() => ReportScenario(signedOut));

    public override async ValueTask DisposeAsync()
    {
        signOut.SignedOut -= OnSignedOut;
        linkHandler?.Dispose();
        unsubscribe?.Invoke();

        await base.DisposeAsync();
    }
}
