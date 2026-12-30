using Boilerplate.Client.Core.Components.Layout.NavMenu;

namespace Boilerplate.Workbench.Components.Preview;

/// <summary>An item of the app's menu in a view, marked by its page's address here too (See WorkbenchComponentActivator).</summary>
public sealed class PreviewNavItem : AppNavItem
{
    [Inject] private NavigationManager NavigationManager { get; set; } = default!;

    protected override void OnParametersSet()
    {
        AdditionalUrls = [.. (AdditionalUrls ?? []).Union(WorkbenchUrls.PreviewOf(Url, NavigationManager))];

        base.OnParametersSet();
    }
}
