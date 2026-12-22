using Bit.Fabric.Client.Core.Components.Layout.Header;

namespace Bit.Fabric.Client.Core.Components.Layout;

public partial class AppShell
{
    [Parameter] public bool? IsIdentityPage { get; set; }
    /// <summary>The top and bottom bars. Without them, the page takes the whole window.</summary>
    [Parameter] public bool ShowBars { get; set; } = true;
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public AppMenuSection[] MenuSections { get; set; } = [];

    /// <summary>
    /// MainLayout passes ChildContent and MenuSections, both class instances, so each of its renders would re-render the
    /// shell, the top bar and its menus as well.
    /// MenuSections is compared by reference, which holds because MainLayout assigns a fully built array and never changes
    /// it afterwards. ChildContent is a new delegate on every MainLayout render, but delegates compare
    /// equal by their target and method; what it renders is MainLayout's Body, which stays the same for a MainLayout's whole
    /// life (a soft restart creates a new one), so ChildContent must not show anything that depends on MainLayout's state.
    /// </summary>
    protected override object? GetParametersRenderKey()
        => (IsIdentityPage, ShowBars, ChildContent, MenuSections, AuthenticationStateTask);

    private string GetMainCssClass()
    {
        return ShowBars is false ? "bare"
             : IsIdentityPage is true ? "identity"
             : IsIdentityPage is false ? "non-identity"
             : string.Empty;
    }
}
