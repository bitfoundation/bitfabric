//+:cnd:noEmit
// [mirror] per platform DI registrations of the maui project - keep in sync with:
// - src/Client/Boilerplate.Client.Maui/Platforms/Android/Extensions/IAndroidServiceCollectionExtensions.cs
// - src/Client/Boilerplate.Client.Maui/Platforms/iOS/Extensions/IIosServiceCollectionExtensions.cs
// - src/Client/Boilerplate.Client.Maui/Platforms/MacCatalyst/Extensions/IMacServiceCollectionExtensions.cs
// - src/Client/Boilerplate.Client.Maui/Platforms/Windows/Extensions/IWindowsServiceCollectionExtensions.cs

using Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView;
using Boilerplate.Client.Linux.Infrastructure.Services;

namespace Microsoft.Extensions.DependencyInjection;

public static partial class ILinuxServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddClientLinuxProjectServices(IConfiguration configuration)
        {
            // Services being registered here can get injected in Client.Linux.

            services.AddLinuxGtk4BlazorWebView();
            services.AddScoped<IAppUpdateService, LinuxAppUpdateService>();
            //#if (notification == true)
            services.AddSingleton<IPushNotificationService, LinuxPushNotificationService>();
            //#endif

            return services;
        }
    }
}
