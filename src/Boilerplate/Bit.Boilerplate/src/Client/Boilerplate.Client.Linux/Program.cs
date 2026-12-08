using Velopack;
using Boilerplate.Client.Maui;
using Boilerplate.Client.Linux.Infrastructure.Services;
using Microsoft.Maui.Platforms.Linux.Gtk4.Platform;
using Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

namespace Boilerplate.Client.Linux;

public class Program : GtkMauiApplication
{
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
}
