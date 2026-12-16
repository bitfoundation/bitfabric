namespace Boilerplate.Shared.Features.AppSettings.Dtos;

/// <summary>What the App settings page gets from the server.</summary>
public partial class AppSettingsDto
{
    /// <summary>The settings the server's classes declare. The page adds those of the classes it runs with.</summary>
    public List<EditableSettingDto> Settings { get; set; } = [];

    /// <summary>The rows the caller may see, the keys the server doesn't know included.</summary>
    public List<AppSettingRowDto> Rows { get; set; } = [];
}
