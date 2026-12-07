namespace Boilerplate.Client.Core.Components;

public partial class AppRoutes
{
    private static readonly ConcurrentDictionary<Type, bool> needsAuthorization = new();

    /// <summary>
    /// What AuthorizeRouteView checks a page for: an [Authorize] that no [AllowAnonymous] lifts.
    /// </summary>
    private static bool NeedsAuthorization(Type pageType) => needsAuthorization.GetOrAdd(pageType, static type =>
    {
        var attributes = type.GetCustomAttributes(inherit: true);
        return attributes.OfType<IAuthorizeData>().Any() && attributes.OfType<IAllowAnonymous>().Any() is false;
    });
}
