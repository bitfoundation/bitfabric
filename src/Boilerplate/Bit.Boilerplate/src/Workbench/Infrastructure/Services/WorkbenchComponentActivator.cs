using System.Diagnostics.CodeAnalysis;
using Boilerplate.Client.Core.Components.Layout.NavMenu;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Creates the components of a circuit as Blazor does, constructor injection included, and records each bit BlazorUI one in
/// <see cref="WorkbenchComponentInstances"/>. The items of the app's menu and bottom bar are made as ones that know their page's
/// address here, so the page shown is marked in them.
/// </summary>
public sealed class WorkbenchComponentActivator(IServiceProvider services, WorkbenchComponentInstances instances) : IComponentActivator
{
    private static readonly ConcurrentDictionary<Type, ObjectFactory> factories = new();

    public IComponent CreateInstance([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type componentType)
    {
        if (componentType == typeof(AppNavItem))
        {
            componentType = typeof(PreviewNavItem);
        }
        else if (componentType == typeof(BitNavBarOption))
        {
            componentType = typeof(PreviewNavBarOption);
        }

        var factory = factories.GetOrAdd(componentType, type => ActivatorUtilities.CreateFactory(type, Type.EmptyTypes));
        var component = (IComponent)factory(services, []);

        if (component is BitComponentBase bitComponent)
        {
            instances.Add(bitComponent);
        }

        return component;
    }
}
