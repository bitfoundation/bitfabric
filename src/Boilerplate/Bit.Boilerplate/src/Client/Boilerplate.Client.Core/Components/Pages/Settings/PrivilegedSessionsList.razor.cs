namespace Boilerplate.Client.Core.Components.Pages.Settings;

public partial class PrivilegedSessionsList
{
    private bool isLoading = true;
    private bool loadFailed;
    private int maxPrivilegedSessionsCount;
    private Guid? removingSessionId;
    private UserSessionDto[] sessions = [];

    [AutoInject] private IUserController userController = default!;


    /// <summary>How many have to go before this device takes a place.</summary>
    private int RemoveCount => sessions.Length - maxPrivilegedSessionsCount + 1;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Load();
    }

    private async Task Load()
    {
        loadFailed = false;

        try
        {
            var user = (await AuthenticationStateTask).User;

            maxPrivilegedSessionsCount = user.GetClaimValue<int>(AppClaimTypes.MAX_PRIVILEGED_SESSIONS);

            sessions = [.. (await userController.GetUserSessions(CurrentCancellationToken))
                .Where(session => session.Privileged && session.Id != user.GetSessionId())
                .OrderBy(session => session.RenewedOn)];
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task Remove(UserSessionDto session)
    {
        if (removingSessionId is not null) return;

        removingSessionId = session.Id;

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

            await userController.RevokeSession(session.Id, CurrentCancellationToken);

            await Load();

            if (loadFailed is false && RemoveCount <= 0)
            {
                // This device takes the free place at its next refresh, and the page that asked for it opens.
                await AuthManager.RefreshToken(requestedBy: nameof(PrivilegedSessionsList));
            }
        }
        finally
        {
            removingSessionId = null;
        }
    }
}
