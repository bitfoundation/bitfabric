namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// Whether something of /features that moves on its own (the carousel of projects built on bit platform) may do so. It may
/// once it has come on the screen, and only where a mouse points: on a phone, every turn of an autoplaying carousel costs the
/// main thread a render on WebAssembly, the page never goes quiet, and a visitor reading with a thumb swipes it themselves
/// (so a phone gets no play/pause button either, since that button is only there while the carousel plays on its own).
/// It starts out not playing, so the page's first render pays for no timer either. Once it may play it stays so, rather than
/// stopping and starting again as it scrolls in and out of view or as a hybrid device goes between its mouse and its touch
/// screen, which would also take back a pause the visitor chose.
/// </summary>
public partial class AppHomeAutoPlayGate
{
    /// <summary>A device whose main pointer is a mouse or a trackpad, rather than a finger.</summary>
    private const string FinePointerQuery = "(hover: hover) and (pointer: fine)";

    /// <summary>
    /// Counted as on the screen a little before it gets there, so that the play/pause button, which comes with the autoplay,
    /// is laid out before the visitor reaches the carousel rather than shifting its dots while they look at them.
    /// </summary>
    private static readonly IntersectionObserverOptions InViewOptions = new() { RootMargin = "0px 0px 200px 0px" };

    /// <summary>What plays, given whether it may play now.</summary>
    [Parameter] public RenderFragment<bool>? ChildContent { get; set; }

    private ElementReference host;
    private ButilSubscription? inViewWatch;
    private bool isFinePointer;
    private bool hasBeenInView;
    private bool isDisposed;

    /// <summary>Whether the last render of this gate was asked for by its own handlers rather than by its parent.</summary>
    private bool isOwnChange;
    private bool renderedMayAutoPlay;

    private bool MayAutoPlay => isFinePointer && hasBeenInView;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        var watch = await host.ObserveIntersection(JSRuntime, OnIntersection, InViewOptions);

        // The gate went while the watch was starting, or the carousel came in view before the watch was handed back
        // (the first callback can get ahead of the interop result on Blazor Server); either way nothing else would stop it.
        if (isDisposed || hasBeenInView)
        {
            await watch.DisposeAsync();
            return;
        }

        inViewWatch = watch;
    }

    private void OnFinePointerChange(bool matched)
    {
        // Kept once it is true (See the class's summary)
        isFinePointer |= matched;
        isOwnChange = true;
    }

    private void OnIntersection(IntersectionObserverEntry[] entries)
    {
        if (hasBeenInView || entries.Any(entry => entry.IsIntersecting) is false)
            return;

        hasBeenInView = true;
        _ = InvokeAsync(async () =>
        {
            isOwnChange = true;
            StateHasChanged();
            await StopWatching();
        });
    }

    /// <summary>
    /// A render this gate asks for itself (the media query answering, the carousel coming in view) runs what it wraps again,
    /// the whole carousel and every one of its items, so it is skipped when it leaves whether that may play as it was:
    /// on a phone, that is every one of them.
    /// </summary>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        // A render of the parent always runs what it wraps again, even when an own render it came after was never asked
        // about (one already queued takes it in) and so left the flag up.
        isOwnChange = false;

        return base.SetParametersAsync(parameters);
    }

    protected override bool ShouldRender()
    {
        var ownChange = isOwnChange;
        isOwnChange = false;

        var shouldRender = base.ShouldRender();

        if (ownChange && MayAutoPlay == renderedMayAutoPlay)
            return false;

        if (shouldRender)
        {
            renderedMayAutoPlay = MayAutoPlay;
        }

        return shouldRender;
    }

    private async Task StopWatching()
    {
        if (inViewWatch is null)
            return;

        var watch = inViewWatch;
        inViewWatch = null;
        await watch.DisposeAsync();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        isDisposed = true;

        await StopWatching();

        await base.DisposeAsync(disposing);
    }
}
