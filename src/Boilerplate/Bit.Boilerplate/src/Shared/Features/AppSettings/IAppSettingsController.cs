using Boilerplate.Shared.Features.AppSettings.Dtos;

namespace Boilerplate.Shared.Features.AppSettings;

/// <summary>
/// <inheritdoc cref="AppFeatures.Management.AppSettings_Manage"/>
/// </summary>
[Route("api/v1/[controller]/[action]/")]
public interface IAppSettingsController : IAppController
{
    [HttpGet, AuthorizedApi]
    Task<AppSettingsDto> GetSettings(CancellationToken cancellationToken);

    /// <summary>Adds or changes a value. Returns it with its new <see cref="AppSettingRowDto.Version"/>.</summary>
    [HttpPost, AuthorizedApi]
    Task<AppSettingRowDto> Save(AppSettingRowDto request, CancellationToken cancellationToken);

    /// <summary>Removes a value, so the setting falls back to the whole app's value, or to appsettings.json.</summary>
    [HttpPost, AuthorizedApi]
    Task Reset(AppSettingRowDto request, CancellationToken cancellationToken);

    /// <summary>
    /// The whole app's values that Server.Web and the clients read: every key saved, but those only the server reads.
    /// The same for everyone, so it is cached as such.
    /// </summary>
    [HttpGet]
    Task<Dictionary<string, string?>> GetClientValues(CancellationToken cancellationToken);
}
