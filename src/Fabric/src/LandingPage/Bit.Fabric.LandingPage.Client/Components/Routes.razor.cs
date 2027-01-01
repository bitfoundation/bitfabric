namespace Bit.Fabric.LandingPage.Client.Components;

public partial class Routes : IDisposable
{
    [AutoInject] private NavigationManager navigationManager = default!;

    [AutoInject] private IStringLocalizer<LandingStrings> localizer = default!;

    // [mirror] the component defaults every page gets - keep in sync with:
    // - src/Client/Bit.Fabric.Client.Core/Components/AppBitParams.razor.cs
    // Only those of the components the landing page uses
    private IBitComponentParams[] bitParams => field ??=
    [
        new BitDeferredParams(BitMarkdownViewerParams.ParamName, () => new BitMarkdownViewerParams { StripBidiControlCharacters = true, Pipeline = BitMarkdownPipelines.Advanced }),
        // What a screen reader says after a link that opens a new tab, in the visitor's language
        new BitDeferredParams(BitLinkParams.ParamName, () => new BitLinkParams { NewTabHint = localizer[nameof(LandingStrings.LinkNewTabHint)] }),
        // A tag's own size leaves its text almost at its border
        new BitDeferredParams(BitTagParams.ParamName, () => new BitTagParams { Styles = new() { Content = "padding-inline:0.5rem" } }),
        new BitDeferredParams(BitPanelParams.ParamName, () => new BitPanelParams { CloseOnBack = true, CloseButtonTitle = localizer[nameof(LandingStrings.Close)] }),
        new BitDeferredParams(BitModalParams.ParamName, () => new BitModalParams { CloseOnBack = true }),
        new BitDeferredParams(BitSnackBarParams.ParamName, () => new BitSnackBarParams { DismissAriaLabel = localizer[nameof(LandingStrings.Close)] }),
        new BitDeferredParams(BitCarouselParams.ParamName, () => new BitCarouselParams
        {
            DotAriaLabel = localizer[nameof(LandingStrings.CarouselDotAriaLabel)],
            DotsAriaLabel = localizer[nameof(LandingStrings.CarouselDotsAriaLabel)],
            PauseButtonAriaLabel = localizer[nameof(LandingStrings.CarouselPauseButtonAriaLabel)],
            PlayButtonAriaLabel = localizer[nameof(LandingStrings.CarouselPlayButtonAriaLabel)]
        })
    ];

    private ErrorBoundary? errorBoundary;

    protected override void OnInitialized() => navigationManager.LocationChanged += LeaveError;

    public void Dispose() => navigationManager.LocationChanged -= LeaveError;

    // The panel took the router's place too, so without this Back and every link would only change the address
    private void LeaveError(object? sender, LocationChangedEventArgs args) => _ = InvokeAsync(() => errorBoundary?.Recover());

    private Task OnNavigateAsync(NavigationContext context)
    {
        if (RendererInfo.IsInteractive is false)
            return Task.CompletedTask;

        var (culture, _) = LandingCultures.Split(navigationManager.ToAbsoluteUri(context.Path).AbsolutePath);

        // WebAssembly started in one culture with only its resources, so a link into the other language reloads the page
        if (culture.Name != CultureInfo.CurrentUICulture.Name)
        {
            navigationManager.NavigateTo(context.Path, forceLoad: true);

            // The router would go on and draw the page in the language it leaves, until the new one is here
            return Task.Delay(Timeout.Infinite, context.CancellationToken);
        }

        return Task.CompletedTask;
    }
}
