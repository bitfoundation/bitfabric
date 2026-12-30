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

    /// <summary>Reads the devices and, once there is room for this one, takes the place, which opens the page that asked for it.</summary>
    private async Task Load()
    {
        isLoading |= loadFailed;
        loadFailed = false;

        try
        {
            var user = (await AuthenticationStateTask).User;

            maxPrivilegedSessionsCount = user.GetClaimValue<int>(AppClaimTypes.MAX_PRIVILEGED_SESSIONS);

            sessions = [.. (await userController.GetUserSessions(CurrentCancellationToken))
                .Where(session => session.Privileged && session.Id != user.GetSessionId())
                .OrderBy(session => session.RenewedOn)];

            if (RemoveCount <= 0)
            {
                var accessToken = await AuthManager.RefreshToken(requestedBy: nameof(PrivilegedSessionsList));

                // The renewal failed, or another device took the place meanwhile
                loadFailed = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).HasClaim(AppClaimTypes.PRIVILEGED_SESSION, "true") is false;
            }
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

            try
            {
                await userController.RevokeSession(session.Id, CurrentCancellationToken);
            }
            catch (ResourceNotFoundException) { } // It has ended already

            await Load();
        }
        finally
        {
            removingSessionId = null;
        }
    }
}
