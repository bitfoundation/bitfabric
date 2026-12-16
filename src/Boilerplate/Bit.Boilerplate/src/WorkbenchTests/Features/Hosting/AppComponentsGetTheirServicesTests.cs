using System.Reflection;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.WorkbenchTests.Features.Hosting;

/// <summary>
/// The Workbench renders the app's own components, so each service one of them injects is registered here too: by
/// Client.Core, or by the Workbench in place of the one each client project registers.
/// </summary>
[TestClass, TestCategory("UnitTest"), DoNotParallelize]
public class AppComponentsGetTheirServicesTests
{
    private readonly string environmentBefore = AppEnvironment.Current;

    [TestCleanup]
    public void Cleanup() => AppEnvironment.Set(environmentBefore);

    [TestMethod]
    public async Task EveryServiceAnAppComponentInjects_Should_BeRegisteredInTheWorkbench()
    {
        await using var app = WorkbenchTestServer.CreateBuilder().Build();
        var isService = app.Services.GetRequiredService<IServiceProviderIsKeyedService>();

        var missing = typeof(AppComponentBase).Assembly.GetTypes()
            .Where(type => type.IsAbstract is false && typeof(IComponent).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Select(property => (type, property, inject: property.GetCustomAttribute<InjectAttribute>())))
            .Where(p => p.inject is not null && p.property.PropertyType.ContainsGenericParameters is false)
            .Where(p => p.inject!.Key is null ? isService.IsService(p.property.PropertyType) is false : isService.IsKeyedService(p.property.PropertyType, p.inject.Key) is false)
            .Select(p => $"{p.type.Name} injects {p.property.PropertyType.FullName}")
            .Distinct()
            .ToArray();

        Assert.IsEmpty(missing, string.Join(Environment.NewLine, missing));
    }
}
