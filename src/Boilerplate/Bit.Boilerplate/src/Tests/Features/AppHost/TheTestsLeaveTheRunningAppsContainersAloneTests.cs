using System.Text;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// The tests start the app host too, beside the app <c>aspire start</c> may be running from the same folder. Their
/// containers and volumes are their own, so they never replace that app's.
/// </summary>
[TestClass]
public class TheTestsLeaveTheRunningAppsContainersAloneTests
{
    [TestMethod]
    public void TheTestsLeaveTheRunningAppsContainersAlone()
    {
        var aspireApp = TestsAssemblyInitializer.AspireApp;

        // The suffix Aspire gives the persistent containers of the app host that runs from this folder.
        var appHostPath = aspireApp.Services.GetRequiredService<IConfiguration>()["AppHost:Path"]!;
        var appSuffix = $"-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(appHostPath.ToLowerInvariant())))[..8].ToLowerInvariant()}";

        var containers = aspireApp.Services.GetRequiredService<DistributedApplicationModel>().Resources.OfType<ContainerResource>().ToArray();

        Assert.IsNotEmpty(containers);

        foreach (var container in containers)
        {
            Assert.IsTrue(aspireApp.ResourceNotifications.TryGetCurrentState(container.Name, out var resourceEvent), $"{container.Name} has no state.");
            Assert.IsFalse(resourceEvent.ResourceId.EndsWith(appSuffix, StringComparison.Ordinal), $"{resourceEvent.ResourceId} is the name of the running app's container.");
        }
    }
}
