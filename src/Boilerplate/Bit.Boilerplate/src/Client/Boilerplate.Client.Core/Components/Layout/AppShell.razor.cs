namespace Boilerplate.Client.Core.Components.Layout;

public partial class AppShell
{
    [Parameter] public bool? IsIdentityPage { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The app's menu, an AppNavMenu declared in MainLayout.razor.</summary>
    [Parameter] public RenderFragment? NavMenu { get; set; }


    /// <summary>
    /// MainLayout passes ChildContent and NavMenu, both RenderFragments, so each of its renders would re-render the shell and
    /// the menu as well. Each is a new delegate on every MainLayout render, but delegates compare equal by their target and
    /// method; what ChildContent renders is MainLayout's Body, which stays the same for a MainLayout's whole life (a soft
    /// restart creates a new one), and NavMenu is the menu's declaration, whose entries follow the sign-in state through
    /// their own AuthorizeViews. So neither must show anything else that depends on MainLayout's state.
    /// </summary>
    protected override object? GetParametersRenderKey()
        => (IsIdentityPage, ChildContent, NavMenu);


    private string GetMainCssClass()
    {
        return IsIdentityPage is true ? "identity"
             : IsIdentityPage is false ? "non-identity"
             : string.Empty;
    }
}
