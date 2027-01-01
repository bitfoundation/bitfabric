using Velopack;
using System.Reflection;
using Boilerplate.Client.Maui;
using Boilerplate.Client.Linux.Infrastructure.Services;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;
using Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

namespace Boilerplate.Client.Linux;

public class Program : GtkMauiApplication
{
    // Set when the app runs from its AppImage, whose files are mounted only while it runs.
    private static readonly string? appImagePath = Environment.GetEnvironmentVariable("APPIMAGE");

    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        // Up front, so MauiTelemetryContext can read WebKitGTK's version.
        GtkBlazorWebView.InitializeWebKit();

        new Program().Run(args);
    }

    protected override MauiApp CreateMauiApp()
    {
        var mauiApp = MauiProgram.CreateMauiApp();

        _ = Task.Run(async () =>
        {
            try
            {
                await ((LinuxAppUpdateService)mauiApp.Services.GetRequiredService<IAppUpdateService>()).Update();
            }
            catch (Exception exp)
            {
                MauiProgram.LogException(exp, reportedBy: nameof(LinuxAppUpdateService));
            }
        });

        return mauiApp;
    }

    // The window has no title yet when the backend names the app's launcher, and AppInfo.Name gives the assembly's name.
    protected override string DesktopEntryName => typeof(Program).Assembly.GetCustomAttribute<AssemblyTitleAttribute>()!.Title;

    protected override bool CreateDesktopEntry => appImagePath is null;

    protected override void OnStarted()
    {
        base.OnStarted();

        if (appImagePath is not null)
        {
            WriteAppImageDesktopEntry(appImagePath);
        }
    }

    /// <summary>
    /// The launcher the backend writes for any other build, pointing at the AppImage and at an icon copied out of it.
    /// </summary>
    private void WriteAppImageDesktopEntry(string appImagePath)
    {
        try
        {
            var dataHome = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            var iconPath = Path.Combine(dataHome, "icons", "hicolor", "scalable", "apps", $"{ApplicationId}.svg");
            Directory.CreateDirectory(Path.GetDirectoryName(iconPath)!);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "hicolor", "scalable", "apps", "appicon.svg"), iconPath, overwrite: true);

            var desktopEntryPath = Path.Combine(dataHome, "applications", $"{ApplicationId}.desktop");
            Directory.CreateDirectory(Path.GetDirectoryName(desktopEntryPath)!);
            File.WriteAllText(desktopEntryPath, string.Join('\n',
            [
                "[Desktop Entry]",
                "Type=Application",
                $"Name={DesktopEntryName}",
                $"Exec=\"{appImagePath}\"",
                $"TryExec={appImagePath}", // Hides the launcher once the AppImage is gone.
                $"Icon={ApplicationId}",
                "Terminal=false",
                $"StartupWMClass={ApplicationId}",
                "Categories=Utility;",
                string.Empty
            ]));
        }
        catch (Exception exp)
        {
            MauiProgram.LogException(exp, reportedBy: nameof(WriteAppImageDesktopEntry));
        }
    }
}
