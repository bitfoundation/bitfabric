using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace Microsoft.Extensions.Configuration;

public static partial class IConfigurationBuilderExtensions
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_providers")]
    private static extern ref List<IConfigurationProvider> GetProviders(WebAssemblyHostConfiguration configuration);

    extension(IConfigurationBuilder builder)
    {
        /// <summary>
        /// Which value wins, from the lowest to the highest. Each file is followed by its appsettings.{environment}.json, if there is one:
        /// 1. Shared/appsettings.json
        /// 2. Client/Client.Core/appsettings.json
        /// 3. The app's own appsettings.json, in Client.Web, Client.Maui, Client.Windows or Client.Linux. Server.Web reads Client.Web's.
        /// 4. Server.Web => ASP.NET Core's own sources: the server's appsettings.json, the user secrets in Development, environment variables and the command line
        ///        https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration#default-application-configuration-sources
        ///    Blazor WebAssembly => Client.Web/wwwroot/appsettings.json
        ///    Windows => environment variables
        /// 5. What was saved on the App settings page (See AppSettingsConfigurationProvider)
        /// A server that runs only the api reads 1, 4 and 5 (See AddSharedConfigurations).
        /// </summary>
        public IConfigurationBuilder AddClientConfigurations(string clientEntryAssemblyName)
        {
            IConfigurationBuilder configBuilder = AppPlatform.IsBrowser ? new WebAssemblyHostConfiguration() : new ConfigurationBuilder();

            var sharedAssembly = Assembly.Load("Boilerplate.Shared");

            configBuilder.AddJsonStream(sharedAssembly.GetManifestResourceStream("Boilerplate.Shared.appsettings.json")!);

            var envSharedAppSettings = sharedAssembly.GetManifestResourceStream($"Boilerplate.Shared.appsettings.{AppEnvironment.Current}.json");
            if (envSharedAppSettings != null)
            {
                configBuilder.AddJsonStream(envSharedAppSettings);
            }

            var clientCoreAssembly = AppDomain.CurrentDomain.GetAssemblies().Single(asm => asm.GetName()?.Name is "Boilerplate.Client.Core");

            configBuilder.AddJsonStream(clientCoreAssembly.GetManifestResourceStream("Boilerplate.Client.Core.appsettings.json")!);

            var envClientCoreAppSettings = clientCoreAssembly.GetManifestResourceStream($"Boilerplate.Client.Core.appsettings.{AppEnvironment.Current}.json");
            if (envClientCoreAppSettings != null)
            {
                configBuilder.AddJsonStream(envClientCoreAppSettings);
            }

            var clientEntryAssembly = Assembly.Load(clientEntryAssemblyName);

            configBuilder.AddJsonStream(clientEntryAssembly.GetManifestResourceStream($"{clientEntryAssemblyName}.appsettings.json")!);

            var envAppSettings = clientEntryAssembly.GetManifestResourceStream($"{clientEntryAssemblyName}.appsettings.{AppEnvironment.Current}.json");
            if (envAppSettings != null)
            {
                configBuilder.AddJsonStream(envAppSettings);
            }

            if (AppPlatform.IsBrowser)
            {
                GetProviders((WebAssemblyHostConfiguration)builder) =
                    [.. ((IConfigurationRoot)configBuilder).Providers.Union(((IConfigurationRoot)builder).Providers)];
            }
            else if (AppPlatform.IsBlazorHybrid)
            {
                foreach (var source in configBuilder.Sources)
                {
                    builder.Sources.Add(source);
                }
            }
            else
            {
                var originalSources = builder.Sources.ToList();
                builder.Sources.Clear();
                foreach (var source in configBuilder.Sources.Union(originalSources))
                {
                    builder.Sources.Add(source);
                }
            }

            return builder;
        }
    }
}
