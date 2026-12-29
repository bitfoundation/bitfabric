//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Settings;

public partial class SessionsSection
{
    /// <summary>
    /// <inheritdoc cref="Parameters.IsOnline"/>
    /// </summary>
    [CascadingParameter(Name = Parameters.IsOnline)] public bool? IsOnline { get; set; }

    [CascadingParameter(Name = BitAppShell.Container)] public ElementReference? PageScroller { get; set; }

    private bool isLoading;
    private bool loadFailed;
    private Guid? currentSessionId;
    private UserSessionDto? currentSession;
    private int currentPrivilegedSessionsCount;
    private int maxPrivilegedSessionsCount;
    private bool hasUnlimitedPrivilegedSessions;
    private List<Guid> revokingSessionIds = [];
    private UserSessionDto[] otherSessions = [];
    private UserSessionDto[] applicationSessions = [];
    private UserSessionDto? applicationToRevoke;
    private bool isRevokeApplicationDialogOpen;
    private bool isRevokeOthersDialogOpen;

    [AutoInject] private IUserController userController = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadSessions();
    }


    private async Task LoadSessions(bool showLoading = true)
    {
        if (showLoading)
        {
            isLoading = true;
        }

        loadFailed = false;

        try
        {
            var user = (await AuthenticationStateTask).User;
            currentSessionId = user.GetSessionId();

            var userSessions = await userController.GetUserSessions(CurrentCancellationToken);
            otherSessions = userSessions.Where(s => s.Id != currentSessionId && s.IsAuthorizedApplication is false).ToArray();
            applicationSessions = userSessions.Where(s => s.IsAuthorizedApplication).ToArray();

            currentSession = userSessions.SingleOrDefault(s => s.Id == currentSessionId);

            if (currentSession is null)
            {
                SnackBarService.Warning(Localizer[nameof(AppStrings.SessionNoLongerValidMessage)]);
            }

            maxPrivilegedSessionsCount = user.GetClaimValue<int>(AppClaimTypes.MAX_PRIVILEGED_SESSIONS);
            hasUnlimitedPrivilegedSessions = user.HasClaim(AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
                AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS.ToString(CultureInfo.InvariantCulture));
            currentPrivilegedSessionsCount = userSessions.Count(us => us.Privileged);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = currentSession is null; // A failed refresh leaves the sessions shown
            ExceptionHandler.Handle(exp, loadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
        }
        finally
        {
            if (showLoading)
            {
                isLoading = false;
            }
        }
    }

    private void AskToRevokeApplication(UserSessionDto session) => (applicationToRevoke, isRevokeApplicationDialogOpen) = (session, true);

    private async Task RevokeApplication()
    {
        if (applicationToRevoke is null) return;

        await RevokeSession(applicationToRevoke);
    }

    private async Task RevokeOtherSessions()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userController.RevokeOtherSessions(CurrentCancellationToken);

        await LoadSessions();
    }

    private async Task RevokeSession(UserSessionDto session)
    {
        if (revokingSessionIds.Contains(session.Id) || session.Id == currentSessionId) return;

        revokingSessionIds.Add(session.Id);

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
            {
                await userController.RevokeSession(session.Id, CurrentCancellationToken);
                SnackBarService.Success(Localizer[nameof(AppStrings.RemoveSessionSuccessMessage)]);
                await LoadSessions();
            }
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            revokingSessionIds.Remove(session.Id);
        }
    }
}
