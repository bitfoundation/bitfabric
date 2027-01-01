// [mirror] per platform DI registrations of the maui project - keep in sync with:
// - src/Client/Bit.Fabric.Client.Maui/Platforms/Android/Extensions/IAndroidServiceCollectionExtensions.cs
// - src/Client/Bit.Fabric.Client.Maui/Platforms/MacCatalyst/Extensions/IMacServiceCollectionExtensions.cs
// - src/Client/Bit.Fabric.Client.Maui/Platforms/Windows/Extensions/IWindowsServiceCollectionExtensions.cs

using Bit.Fabric.Client.Maui.Platforms.Apple.Services;
using Bit.Fabric.Client.Maui.Platforms.iOS.Services;

namespace Microsoft.Extensions.DependencyInjection;

public static partial class IIosServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddClientMauiProjectIosServices(IConfiguration configuration)
        {
            // Services registered in this class can be injected in iOS.

            services.AddSingleton<IOneTapSignInService, iOSOneTapSignInService>();
            services.AddSingleton<IPushNotificationService, ApplePushNotificationService>();

            return services;
        }
    }
}
