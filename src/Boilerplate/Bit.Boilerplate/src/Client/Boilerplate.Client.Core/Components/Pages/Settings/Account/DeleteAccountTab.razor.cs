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
                await userController.Delete(CurrentCancellationToken);

                //#if (offlineDb == true)
                await offlineDb.DeleteAccount();
                //#endif

                await AuthManager.SignOut(CurrentCancellationToken);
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
