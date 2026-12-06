//+:cnd:noEmit
using System.Reflection;
using Boilerplate.Client.Core;
using Microsoft.Extensions.Options;

namespace Boilerplate.Tests.Features.Configuration;

[TestClass]
public class ClientSettingsAreReadRightTests
{
    /// <summary>
    /// <c>AddClientConfigurations</c> reflects over the already-loaded client assemblies, so they are loaded first.
    /// </summary>
    [ClassInitialize]
    public static void EnsureClientAssembliesLoaded(TestContext _)
    {
        Assembly.Load("Boilerplate.Client.Core");
        Assembly.Load("Boilerplate.Client.Web");
    }

    /// <summary>
    /// A deployment's own settings, from its environment or its host, win over the appsettings the apps ship with, or the
    /// deployed app calls the wrong server. And a wrong setting fails the WebAssembly, MAUI and Windows apps as they start,
    /// with a message that says which, rather than misbehaving later: those hosts build their services without the
    /// generic host, so nothing would run the settings' validation otherwise.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ClientSettingsAreReadRight()
    {
        var builder = new ConfigurationBuilder();
        builder.AddInMemoryCollection(new Dictionary<string, string?> { ["ServerAddress"] = "https://overridden.example/" });

        Assert.AreEqual("https://overridden.example/", builder.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web").Build()["ServerAddress"],
            "The shipped appsettings win over the deployment's own server address.");

        // Whitespace survives the address check made while the services are registered, so only the settings' validation can refuse it.
        using var serviceProvider = BuildClientServiceProvider(new() { ["ServerAddress"] = "   " });
        //#if (framework == 'net11.0')

        var startupValidators = serviceProvider.GetServices<IAsyncStartupValidator>().ToArray();
        Assert.IsNotEmpty(startupValidators, "The client hosts' explicit validation at start has nothing to run.");

        await Assert.ThrowsExactlyAsync<OptionsValidationException>(async () =>
        {
            foreach (var startupValidator in startupValidators)
            {
                await startupValidator.ValidateAsync();
            }
        }, "An app with a blank server address starts.");
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif

        var startupValidator = serviceProvider.GetService<IStartupValidator>();
        Assert.IsNotNull(startupValidator, "The client hosts' explicit validation at start has nothing to run.");
        Assert.ThrowsExactly<OptionsValidationException>(() => startupValidator.Validate(), "An app with a blank server address starts.");
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif

        Assert.ThrowsExactly<OptionsValidationException>(() => serviceProvider.GetRequiredService<ClientCoreSettings>(),
            "The app is handed settings that failed their validation.");
    }

    private static ServiceProvider BuildClientServiceProvider(Dictionary<string, string?> overrides)
    {
        var configurationBuilder = new ConfigurationBuilder()
            .AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web")
            .AddInMemoryCollection(overrides);

        var services = new ServiceCollection();

        services.AddClientCoreProjectServices(configurationBuilder.Build());

        return services.BuildServiceProvider();
    }
}
