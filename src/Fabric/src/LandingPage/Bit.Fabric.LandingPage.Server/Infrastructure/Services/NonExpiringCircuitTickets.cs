// [mirror] circuit tickets that don't expire - keep in sync with:
// - src/Server/Bit.Fabric.Server.Web/Infrastructure/Services/NonExpiringCircuitTickets.cs
using Microsoft.AspNetCore.DataProtection;

namespace Bit.Fabric.LandingPage.Server.Infrastructure.Services;

/// <summary>
/// A page with a Blazor Server or Auto component carries, in its component markers, the ticket a circuit starts with, and
/// ASP.NET Core protects it to expire 5 minutes after the page is rendered, with no setting to change it. A page the
/// output cache or the CDN kept any longer could then no longer start its circuit. The ticket names only the component
/// and its parameters, and each circuit reads it once, so it stays valid for as long as the keys that protect it do.
/// </summary>
public sealed class NonExpiringCircuitTickets(IDataProtectionProvider provider) : IDataProtectionProvider
{
    /// <summary>ServerComponentSerializationSettings.DataProtectionProviderPurpose in dotnet/aspnetcore.</summary>
    public const string TicketPurpose = "Microsoft.AspNetCore.Components.ComponentDescriptorSerializer,V1";

    public IDataProtector CreateProtector(string purpose) => purpose is TicketPurpose
        ? new NonExpiringProtector(provider.CreateProtector(purpose).ToTimeLimitedDataProtector())
        : provider.CreateProtector(purpose);

    /// <summary>Wraps the site's data protection, whichever registered it, so the circuit tickets don't expire.</summary>
    public static void Add(IServiceCollection services)
    {
        services.AddDataProtection();
        var dataProtection = services.Last(descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
        services.Replace(ServiceDescriptor.Singleton<IDataProtectionProvider>(serviceProvider => new NonExpiringCircuitTickets((IDataProtectionProvider)(
            dataProtection.ImplementationInstance
            ?? dataProtection.ImplementationFactory?.Invoke(serviceProvider)
            ?? ActivatorUtilities.CreateInstance(serviceProvider, dataProtection.ImplementationType!)))));
    }

    /// <summary>
    /// Blazor reads a time-limited protector as it is (ToTimeLimitedDataProtector), so this one writes every ticket as
    /// never expiring.
    /// </summary>
    private sealed class NonExpiringProtector(ITimeLimitedDataProtector protector) : ITimeLimitedDataProtector
    {
        public ITimeLimitedDataProtector CreateProtector(string purpose) => new NonExpiringProtector(protector.CreateProtector(purpose));

        IDataProtector IDataProtectionProvider.CreateProtector(string purpose) => CreateProtector(purpose);

        public byte[] Protect(byte[] plaintext, DateTimeOffset expiration) => protector.Protect(plaintext, DateTimeOffset.MaxValue);

        public byte[] Unprotect(byte[] protectedData, out DateTimeOffset expiration) => protector.Unprotect(protectedData, out expiration);

        public byte[] Protect(byte[] plaintext) => protector.Protect(plaintext);

        public byte[] Unprotect(byte[] protectedData) => protector.Unprotect(protectedData);
    }
}
