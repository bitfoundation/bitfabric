namespace Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

/// <summary>
/// Whether something of /features that moves on its own (the carousel of projects built on bit platform) may do so. It may
/// once it has come on the screen, and only where a mouse points: on a phone, every turn of an autoplaying carousel costs the
/// main thread a render on WebAssembly, the page never goes quiet, and a visitor reading with a thumb swipes it themselves.
/// It starts out not playing, so the page's first render pays for no timer either. Once it may play it stays so, rather than
/// stopping and starting again as it scrolls in and out of view, which would also take back a pause the visitor chose.
/// </summary>
public partial class AppHomeAutoPlayGate
{
    /// <summary>A device whose main pointer is a mouse or a trackpad, rather than a finger.</summary>
    private const string FinePointerQuery = "(hover: hover) and (pointer: fine)";

    /// <summary>What plays, given whether it may play now.</summary>
    [Parameter] public RenderFragment<bool>? ChildContent { get; set; }

    private ElementReference host;
    private ButilSubscription? inViewWatch;
    private bool isFinePointer;
    private bool hasBeenInView;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        inViewWatch = await host.ObserveIntersection(JSRuntime, OnIntersection);
    }

    private void OnFinePointerChange(bool matched)
    {
        isFinePointer = matched;
    }

    private void OnIntersection(IntersectionObserverEntry[] entries)
    {
        if (hasBeenInView || entries.Any(entry => entry.IsIntersecting) is false)
            return;

        hasBeenInView = true;
        _ = InvokeAsync(async () =>
        {
            StateHasChanged();
            await StopWatching();
        });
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
        await StopWatching();

        await base.DisposeAsync(disposing);
    }
}
