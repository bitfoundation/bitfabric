namespace Boilerplate.Client.Core.Infrastructure.Services;

public partial class ThemeService
{
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private BitThemeManager bitThemeManager = default!;
    [AutoInject] private IStorageService storageService = default!;
    [AutoInject] private IBitDeviceCoordinator bitDeviceCoordinator = default!;

    private AppThemeType? appliedTheme;

    /// <summary>
    /// The theme the user picked. Without one the app follows the device. Read by the native heads at launch, before
    /// their WebView exists (See MauiProgram and Windows' Program).
    /// </summary>
    public const string THEME_STORAGE_KEY = "Theme";

    public async Task<AppThemeType> GetCurrentTheme()
    {
        return ToAppTheme(await bitThemeManager.GetCurrentThemeAsync());
    }

    public async Task<AppThemeType> ToggleTheme()
    {
        if (AppPlatform.IsBlazorHybrid)
        {
            // bit BlazorUI's own copy lives in the WebView, which isn't up yet when the native chrome is painted. Stored
            // before the toggle, whose change the native chrome reads it for.
            var pick = await GetCurrentTheme() is AppThemeType.Dark ? AppThemeType.Light : AppThemeType.Dark;
            await storageService.SetItem(THEME_STORAGE_KEY, pick.ToString(), persistent: true);
        }

        return await ApplyTheme(await bitThemeManager.ToggleDarkLightAsync());
    }

    public async Task<AppThemeType> ApplyTheme(string? themeName)
    {
        var theme = ToAppTheme(themeName);

        if (appliedTheme == theme) return theme;

        appliedTheme = theme;

        await bitDeviceCoordinator.ApplyTheme(theme is AppThemeType.Dark);

        pubSubService.Publish(ClientAppMessages.THEME_CHANGED, theme);

        return theme;
    }

    private static AppThemeType ToAppTheme(string? themeName)
    {
        return themeName?.EndsWith("dark", StringComparison.OrdinalIgnoreCase) is true
            ? AppThemeType.Dark
            : AppThemeType.Light;
    }
}
