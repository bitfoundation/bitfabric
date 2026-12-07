//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Management;

public partial class UsersPage
{
    private UserDto? selectedUser;
    private int? onlineUsersCount;
    private bool isIdCopied;
    private bool isLoadingSessions;
    private string? sessionSearchText;
    private bool isDeleteUserDialogOpen;
    private bool isRevokeAllUserSessionsDialogOpen;
    private CancellationTokenSource? loadUserSessionsCts;
    private List<UserSessionDto> allUserSessions = [];
    private List<UserSessionDto> filteredDeviceSessions = [];
    private List<UserSessionDto> filteredApplicationSessions = [];
    private UserSessionDto? applicationToRevoke;
    private bool isRevokeApplicationDialogOpen;
    private AppPagedList<UserDto> usersList = default!;


    [AutoInject] HttpClient httpClient = default!;
    [AutoInject] Clipboard clipboard = default!;
    [AutoInject] FileSaveService fileSaveService = default!;
    [AutoInject] IUserManagementController userManagementController = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadOnlineUsersCount();
    }

    private async Task<PagedResponse<UserDto>> LoadUsers(AppPagedListRequest request)
    {
        // Ordered by Id last, so users that tie on the name and email, such as phone-only ones, keep one order from page to page.
        var query = request.ToODataQuery($"{nameof(UserDto.FullName)} asc, {nameof(UserDto.Email)} asc, {nameof(UserDto.Id)} asc",
                                         nameof(UserDto.FullName), nameof(UserDto.Email), nameof(UserDto.PhoneNumber), nameof(UserDto.UserName));

        return await userManagementController.WithQuery(query).GetUsers(request.CancellationToken);
    }

    private async Task RefreshData()
    {
        await SelectUser(null);

        await Task.WhenAll(usersList.RefreshAsync(), LoadOnlineUsersCount());
    }

    private async Task LoadOnlineUsersCount()
    {
        onlineUsersCount = await userManagementController.GetOnlineUsersCount(CurrentCancellationToken);
    }

    private async Task SelectUser(UserDto? user)
    {
        selectedUser = user;
        isIdCopied = false;
        sessionSearchText = null;

        await LoadSessions(user);
    }

    private async Task LoadSessions(UserDto? user)
    {
        CancellationTokenSource? loadCts = null;

        try
        {
            if (loadUserSessionsCts is not null)
            {
                using var previousCts = loadUserSessionsCts;
                loadUserSessionsCts = null;
                await previousCts.TryCancel();
            }

            allUserSessions = [];
            filteredDeviceSessions = [];
            filteredApplicationSessions = [];

            if (user is null) return;

            loadCts = loadUserSessionsCts = new();
            isLoadingSessions = true;

            var userSessions = await userManagementController.GetUserSessions(user.Id, loadCts.Token);

            if (ReferenceEquals(loadUserSessionsCts, loadCts) is false) return; // Another user was selected meanwhile, so these sessions aren't theirs.

            allUserSessions = userSessions;

            SearchSessions();
        }
        finally
        {
            // Only the newest load clears the flag: an older one that ends later must not stop the newer one's spinner.
            if (loadCts is not null && ReferenceEquals(loadUserSessionsCts, loadCts))
            {
                isLoadingSessions = false;
            }
        }
    }

    private async Task DeleteUser()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.Delete(selectedUser.Id, CurrentCancellationToken);

        await RefreshData();
    }

    /// <summary>
    /// The same zip the user can download for themselves (See <c>PrivacySection</c>), for a request that arrived by
    /// e-mail, through a representative, or from somebody who can no longer sign in.
    /// </summary>
    private async Task ExportUserPersonalData()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        using var response = await httpClient.GetAsync($"{IUserManagementController.ExportPersonalDataUri}/{selectedUser.Id}", CurrentCancellationToken);

        var fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "personal-data.zip";
        var content = await response.Content.ReadAsByteArrayAsync(CurrentCancellationToken);

        await fileSaveService.Save(fileName, "application/zip", content);
    }

    private async Task CopyUserId()
    {
        if (selectedUser is null) return;

        await clipboard.WriteText(selectedUser.Id.ToString());

        isIdCopied = true;
    }

    private string GenderText(Gender? gender) => gender switch
    {
        Gender.Male => Localizer[nameof(AppStrings.GenderMale)],
        Gender.Female => Localizer[nameof(AppStrings.GenderFemale)],
        Gender.Other => Localizer[nameof(AppStrings.GenderOther)],
        _ => "—"
    };

    private async Task RevokeUserSession(UserSessionDto session)
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeUserSession(session.Id, CurrentCancellationToken);

        await LoadSessions(selectedUser);
    }

    private void AskToRevokeApplication(UserSessionDto session) => (applicationToRevoke, isRevokeApplicationDialogOpen) = (session, true);

    private async Task RevokeApplication()
    {
        if (applicationToRevoke is null) return;

        await RevokeUserSession(applicationToRevoke);
    }

    private async Task RevokeAllSessions()
    {
        if (selectedUser is null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await userManagementController.RevokeAllUserSessions(selectedUser.Id, CurrentCancellationToken);

        await LoadSessions(selectedUser);
    }

    private void SearchSessions()
    {
        var filteredUserSessions = allUserSessions;

        if (string.IsNullOrWhiteSpace(sessionSearchText) is false)
        {
            var t = sessionSearchText.Trim();
            filteredUserSessions = [.. allUserSessions.Where(us => string.Join('|', us.IP, us.Address, us.DeviceInfo, us.OAuthClientName, us.OAuthClientId, TimeZoneService.ToLocalTime(us.RenewedOnDateTimeOffset), us.Id).Contains(t, StringComparison.InvariantCultureIgnoreCase))];
        }

        filteredDeviceSessions = [.. filteredUserSessions.Where(us => us.IsAuthorizedApplication is false)];
        filteredApplicationSessions = [.. filteredUserSessions.Where(us => us.IsAuthorizedApplication)];
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (loadUserSessionsCts is not null)
        {
            await loadUserSessionsCts.TryCancel();
            loadUserSessionsCts.Dispose();
        }

        await base.DisposeAsync(disposing);
    }
}
