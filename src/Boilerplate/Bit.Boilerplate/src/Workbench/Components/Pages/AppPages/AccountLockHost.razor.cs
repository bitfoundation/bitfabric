using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class AccountLockHost
{
    public const string DialogSwitch = "dialog";
    public const string Unlock = "unlock";

    private bool isOpen = true;
    private DeviceUserSessionDto otherAccount = default!;

    private bool IsUnlock => Scenario.GetSwitch(DialogSwitch) is Unlock;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        // Another account signed in on this device, which its user locked.
        var other = Scenario.User is 1 ? 0 : 1;
        var user = WorkbenchDemoUsers.Find(other);
        otherAccount = new() { UserId = WorkbenchClaims.UserIdOf(other), FullName = Localizer[user.NameKey], Email = user.Email, HasProfileImage = true, Version = "0" };
    }

    private void Close()
    {
        isOpen = false;
        StateHasChanged();
    }
}
