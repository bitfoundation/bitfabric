
namespace Boilerplate.Client.Core.Components.Common;

public partial class LoadingComponent
{
    [Parameter] public string Color { get; set; } = $"var({BitCss.Var.Color.Primary.Main}, #1276C6)";

    /// <summary>
    /// Renders the Loading component in full-screen mode that renders over all other components.
    /// </summary>
    [Parameter] public bool FullScreen { get; set; }

    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    /// <summary>
    /// App.razor also puts it, without a render mode, in a page that isn't pre-rendered. It is never removed from there, so it
    /// falls behind the content once that comes, and a screen reader isn't told of it.
    /// </summary>
    private bool IsLeftInPage => RendererInfo.IsInteractive is false;
}
