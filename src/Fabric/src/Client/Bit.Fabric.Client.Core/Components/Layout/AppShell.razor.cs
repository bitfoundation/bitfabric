using Bit.Fabric.Client.Core.Components.Layout.Header;

namespace Bit.Fabric.Client.Core.Components.Layout;

public partial class AppShell
{
    [Parameter] public bool? IsIdentityPage { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public AppMenuSection[] MenuSections { get; set; } = [];
    [Parameter] public AppMenuLink[] ManagementLinks { get; set; } = [];

    /// <summary>
    /// MainLayout passes ChildContent, MenuSections and ManagementLinks, all class instances, so each of its renders would
    /// re-render the shell, the top bar and its menus as well.
    /// MenuSections and ManagementLinks are compared by reference, which holds because MainLayout assigns fully built arrays
    /// and never changes them afterwards. ChildContent is a new delegate on every MainLayout render, but delegates compare
    /// equal by their target and method; what it renders is MainLayout's Body, which stays the same for a MainLayout's whole
    /// life (a soft restart creates a new one), so ChildContent must not show anything that depends on MainLayout's state.
    /// </summary>
    protected override object? GetParametersRenderKey()
        => (IsIdentityPage, ChildContent, MenuSections, ManagementLinks, AuthenticationStateTask);

    private string GetMainCssClass()
    {
        return IsIdentityPage is true ? "identity"
             : IsIdentityPage is false ? "non-identity"
             : string.Empty;
    }
}
