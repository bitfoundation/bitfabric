namespace Boilerplate.Client.Core.Components.Layout;

public partial class AppShell
{
    [Parameter] public bool? IsIdentityPage { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The app's menu, an AppNavMenu declared in MainLayout.razor.</summary>
    [Parameter] public RenderFragment? NavMenu { get; set; }

    /// <summary>
    /// Below 960px the nav panel stays closed until the header's menu button opens it, so the menu, its items and their
    /// AuthorizeViews render right after the page's first render instead of delaying it.
    /// </summary>
    private bool navMenuDeferred;

    protected override async Task OnInitAsync()
    {
        navMenuDeferred = PerfMarks.Off("defer") is false && JSRuntime is IJSInProcessRuntime js && js.Invoke<bool>("perfIsNarrow");
        await base.OnInitAsync();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        if (navMenuDeferred)
        {
            // A render asked for here would run in the same browser task as the first one, before the browser paints it.
            await Task.Delay(1);
            navMenuDeferred = false;
            StateHasChanged();
        }
        await base.OnAfterFirstRenderAsync();
    }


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
