using System.Text.Json;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class AccountLockHost
{
    public const string DialogSwitch = "dialog";
    public const string Unlock = "unlock";
    public const string UnlockLast = "unlock-last";

    /// <summary>Opens the other account; any other PIN is a wrong one.</summary>
    public const string Pin = "12345678";

    [AutoInject] private AccountPinCipher pinCipher = default!;
    [AutoInject] private IStorageService storageService = default!;

    private bool isOpen;
    private bool isShown;
    private string? shownDialog;
    private DeviceUserSessionDto otherAccount = default!;

    private string? Dialog => Scenario.GetSwitch(DialogSwitch);
    private bool IsUnlock => Dialog is Unlock or UnlockLast;

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        if (isShown && shownDialog == Dialog) return;
        (isShown, shownDialog) = (true, Dialog);

        await Open();
    }

    private async Task Open()
    {
        if (IsUnlock)
        {
            await KeepLockedAccount();
        }

        isOpen = true;
    }

    // Kept as AuthManager keeps a locked account, so the app's own code checks the PIN and counts the tries.
    private async Task KeepLockedAccount()
    {
        var other = Scenario.User is 1 ? 0 : 1;
        var user = WorkbenchDemoUsers.Find(other);
        var pinLock = await pinCipher.CreateLock(Pin);
        var tokens = new TokenResponseDto
        {
            AccessToken = WorkbenchClaims.AccessToken(WorkbenchClaims.Of(Scenario with { User = other }), DateTimeOffset.UtcNow, elevatedUntil: null),
            RefreshToken = WorkbenchViewStorage.RefreshToken
        };

        otherAccount = new()
        {
            UserId = WorkbenchClaims.UserIdOf(other),
            FullName = Localizer[user.NameKey],
            Email = user.Email,
            HasProfileImage = true,
            Version = "0",
            PinLock = pinLock,
            SealedTokens = await pinCipher.Seal(pinLock, JsonSerializer.SerializeToUtf8Bytes(tokens, IdentityJsonContext.Default.TokenResponseDto)),
            RefreshTokenExpiresOn = DateTimeOffset.UtcNow.AddDays(14),
            FailedPinAttempts = Dialog is UnlockLast ? AccountPinCipher.MaxFailedAttempts - 1 : 0
        };

        await storageService.SetItem("user_sessions", JsonSerializer.Serialize([otherAccount], IdentityJsonContext.Default.ListDeviceUserSessionDto));
    }

    private void Close()
    {
        isOpen = false;
        StateHasChanged();
    }
}
