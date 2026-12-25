using System.Runtime.Loader;

namespace Boilerplate.Client.Core.Components;

public partial class AppRoutes
{
    /// <summary>
    /// The assemblies the router reads its pages from: Client.Core's and the running app's own, such as its AboutPage.
    /// Belemetry names the page views after the same routes (See ConfigureDeviceTelemetry).
    /// </summary>
    public static IEnumerable<Assembly> PageAssemblies => AssemblyLoadContext.Default.Assemblies.Where(asm => asm.GetName().Name?.Contains("Boilerplate.Client") is true);

    private static readonly ConcurrentDictionary<Type, bool> needsAuthorization = new();

    /// <summary>
    /// What AppAuthorizeRouteView checks a page for: an [Authorize] that no [AllowAnonymous] lifts.
    /// </summary>
    private static bool NeedsAuthorization(Type pageType) => needsAuthorization.GetOrAdd(pageType, static type =>
    {
        var attributes = type.GetCustomAttributes(inherit: true);
        return attributes.OfType<IAuthorizeData>().Any() && attributes.OfType<IAllowAnonymous>().Any() is false;
    });
}
