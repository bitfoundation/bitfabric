using Microsoft.AspNetCore.Components.Rendering;

namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// A group of the app's menu (See <see cref="AppNavMenu"/>): the items declared in it, each shown or hidden by its own
/// <c>AuthorizeView</c>. A group none of whose items shows isn't in the menu either.
/// </summary>
public class AppNavGroup : AppNavEntry
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<AppNavGroup>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<AppNavGroup>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<AppNavGroup>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<AppNavGroup>.ChildContent), ChildContent);
        builder.CloseComponent();
    }
}
