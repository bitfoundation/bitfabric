using Bit.Belemetry;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class PageViewsAreNamedAfterTheirRoutesTests
{
    /// <summary>
    /// A page view is named after the route its path matches, so the views of one page share one name. Belemetry finds the
    /// routes from the entry assembly and the libraries it references, but a Native AOT app keeps no metadata of an
    /// assembly's references: the Android, iOS, macOS and Windows apps found only the running app's AboutPage, and named the
    /// views of Client.Core's pages after their paths. Where the app runs on the device, Belemetry reads the router's own
    /// assemblies instead.
    /// </summary>
    [TestMethod]
    public void PageViewsAreNamedAfterTheirRoutes()
    {
        var options = new BelemetryOptions().ConfigureDeviceTelemetry();

        Assert.Contains(typeof(AppRoutes).Assembly, options.Browser.PageRouteAssemblies);
        Assert.AreSequenceEqual(AppRoutes.PageAssemblies, options.Browser.PageRouteAssemblies);
    }
}
