//+:cnd:noEmit
//#if (offlineDb == true)
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;
//#endif

namespace Boilerplate.Client.Core.Components.Pages.Settings.Account;

public partial class DeleteAccountTab
{
    private bool isWaiting;
    private bool isDialogOpen;

    //#if (offlineDb == true)
    [AutoInject] OfflineDb offlineDb = default!;
    //#endif
    [AutoInject] IUserController userController = default!;

    private async Task DeleteAccount()
    {
        if (isWaiting) return;

        isWaiting = true;

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
            {
                //#if (offlineDb == true)
                var userId = (await AuthenticationStateTask).User.GetUserId(); // Deleting the account may sign the user out before the lines below.
                //#endif

                await userController.Delete(CurrentCancellationToken);

                await AuthManager.SignOut(CurrentCancellationToken);

                //#if (offlineDb == true)
                await offlineDb.DeleteAccount(userId); // Signing out closes the data in the user's other tabs, and it can't be deleted while one has it open.
                //#endif
            }
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            isWaiting = false;
        }
    }
}
