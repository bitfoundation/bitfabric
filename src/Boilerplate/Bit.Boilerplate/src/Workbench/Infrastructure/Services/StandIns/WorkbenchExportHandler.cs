using System.Net;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Answers the privacy section's personal data export in the view, from what the user stand-in answers the page with, as the
/// server's export holds what it has stored: a changed email, a removed session or a removed picture shows in the download.
/// As the server's, it needs the session to have confirmed it's the user lately (ELEVATED_ACCESS). An admin's export of
/// another user, from the Users page, is answered the same way from that page's stand-in. Anything else the app's code
/// sends goes on to the Workbench's endpoints.
/// </summary>
public sealed class WorkbenchExportHandler(IUserController userController, IUserManagementController userManagementController, WorkbenchScenarioState scenarioState, IWebHostEnvironment environment) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath.TrimStart('/') ?? string.Empty;

        if (request.Method == HttpMethod.Get && path.StartsWith($"{IUserManagementController.ExportPersonalDataUri}/", StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(path[(IUserManagementController.ExportPersonalDataUri.Length + 1)..], out var otherId))
            return await ExportOf(otherId, request, cancellationToken);

        if (request.Method != HttpMethod.Get || string.Equals(path, IUserController.ExportPersonalDataUri, StringComparison.OrdinalIgnoreCase) is false)
            return await base.SendAsync(request, cancellationToken);

        if (WorkbenchClaims.UserOf(request.Headers.Authorization?.ToString(), elevated: true) is not { } userId)
            return new(HttpStatusCode.Forbidden) { RequestMessage = request };

        var user = await userController.GetCurrentUser(cancellationToken);
        var sessions = await userController.GetUserSessions(cancellationToken);

        // Both follow the view's sign-in, which can change while they load, as they take a while in the Slow state. An export
        // of another account than the token's, or of one account's profile with another's sessions, is refused as a token
        // that's no longer the view's.
        if (user.Id != userId || scenarioState.Scenario.Auth is WorkbenchAuthState.SignedOut || WorkbenchClaims.UserIdOf(scenarioState.Scenario.User) != userId)
            return new(HttpStatusCode.Unauthorized) { RequestMessage = request };

        return Export(user, sessions, request);
    }

    private async Task<HttpResponseMessage> ExportOf(Guid userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (WorkbenchClaims.UserOf(request.Headers.Authorization?.ToString(), elevated: true) is null)
            return new(HttpStatusCode.Forbidden) { RequestMessage = request };

        if ((await userManagementController.GetUsers(cancellationToken)).Items.FirstOrDefault(user => user.Id == userId) is not { } user)
            return new(HttpStatusCode.NotFound) { RequestMessage = request };

        return Export(user, await userManagementController.GetUserSessions(userId, cancellationToken), request);
    }

    private HttpResponseMessage Export(UserDto user, List<UserSessionDto> sessions, HttpRequestMessage request)
    {
        var photo = WorkbenchProfileImages.SampleOf(user.Id) is { } path ? environment.WebRootFileProvider.GetFileInfo(path).PhysicalPath : null;
        var exportedOn = DateTimeOffset.UtcNow;

        var content = new ByteArrayContent(SettingsExports.PersonalData(user, sessions, exportedOn, photo));
        content.Headers.ContentType = new("application/zip");
        content.Headers.ContentDisposition = new("attachment") { FileName = SettingsExports.FileNameOf(user.Id, exportedOn) };

        return new(HttpStatusCode.OK) { Content = content, RequestMessage = request };
    }
}
