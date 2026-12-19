using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// One of /features' (and /contents') three pictures. They come from libraries of their own (Bit.Fabric.LandingPage.Diagrams,
/// bit Blow and bit Bmotion), and downloading, rendering and animating them costs a phone seconds of its main thread on
/// WebAssembly, so a picture is brought in only once its band comes near the screen, and only this slot renders for it: the
/// page around it, hundreds of components, doesn't render again. Until then, or if the libraries never arrive, the page's
/// plain list of the same words (<see cref="ChildContent"/>) is what shows, which is also what search engines read and, once
/// the picture is there, what a screen reader does. Nothing here names a type of those libraries outside the methods that
/// run once they are loaded, which the browser would otherwise resolve first.
/// </summary>
public partial class AppHomePictureSlot
{
    private const string PictureTypeName = "Bit.Fabric.LandingPage.Diagrams.Components.AppHomePictureView, Bit.Fabric.LandingPage.Diagrams";

    private static readonly string[] PictureAssemblies = ["Bit.Fabric.LandingPage.Diagrams.wasm", "Bit.Blow.wasm", "Bit.Bmotion.wasm"];

    private const string BlowStylesheet = "_content/Bit.Blow/bit-blow.css";

    /// <summary>
    /// How far ahead of the screen a picture starts coming in, so it is usually there by the time it is seen. It's measured
    /// against the page's own scrolling element, not the window (See landing.watchNearScreen in landing.js).
    /// </summary>
    private const string NearScreenMargin = "400px 0px";

    /// <summary>
    /// How long the libraries may take to arrive. A download that hangs past it counts as failed, so the next picture that
    /// comes near the screen asks for them again rather than waiting on it for the rest of the visit.
    /// </summary>
    private static readonly TimeSpan PictureLoadTimeout = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The download every slot of the browser shares, so the three pictures of a page ask for the libraries once. A failed
    /// one is asked for again by the next picture that comes near the screen.
    /// </summary>
    private static Task<Type>? pictureTypeLoad;

    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;

    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    /// <summary>Which picture: going-live, protection or ai-dlc.</summary>
    [Parameter, EditorRequired] public string Picture { get; set; } = default!;

    /// <summary>The picture's words as a plain list, given whether the picture is shown in front of them.</summary>
    [Parameter] public RenderFragment<bool>? ChildContent { get; set; }

    private ElementReference host;
    private DotNetObjectReference<AppHomePictureSlot>? dotnetObj;
    private IJSObjectReference? nearScreenWatch;
    private bool isComing;
    private bool isDisposed;
    private Type? pictureType;
    private Dictionary<string, object?>? pictureParameters;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // A picture already in follows a change of its parameters, the page's direction among them
        if (pictureType is not null)
        {
            pictureParameters = PictureParameters();
        }
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        dotnetObj = DotNetObjectReference.Create(this);

        var watch = await JSRuntime.InvokeAsync<IJSObjectReference>("landing.watchNearScreen", host, dotnetObj, NearScreenMargin);

        // The picture may have come in, or the slot gone, while the watch was starting
        if (isDisposed || pictureType is not null)
        {
            await Stop(watch);
            return;
        }

        nearScreenWatch = watch;
    }

    /// <summary>Called by landing.watchNearScreen each time the slot's band comes near the screen.</summary>
    [JSInvokable]
    public Task OnNearScreen() => InvokeAsync(() =>
    {
        if (isComing || isDisposed || pictureType is not null)
            return Task.CompletedTask;

        isComing = true;
        return BringIn();
    });

    /// <summary>
    /// Brings the picture in. A download that fails leaves the plain list in its place and says nothing: the visitor has lost
    /// only an animation. The picture is asked for again when its band next comes near the screen.
    /// </summary>
    private async Task BringIn()
    {
        try
        {
            // Blow's stylesheet is asked for along with the libraries, and the picture waits for both, so it never shows
            // unstyled. It isn't in the page from the start, so it doesn't hold up the page's first paint.
            var stylesheet = JSRuntime.InvokeVoidAsync("landing.loadAssets", new[] { BlowStylesheet }, Array.Empty<string>()).AsTask();

            Type type;
            try
            {
                type = await LoadPictureType();
            }
            catch
            {
                return; // Reported once, by the download itself
            }

            try
            {
                await stylesheet;
            }
            catch (JSException) { } // The picture still shows; the stylesheet is asked for again the next time

            if (isDisposed)
                return;

            pictureParameters = PictureParameters();
            pictureType = type;
            StateHasChanged();

            // The picture is in for good, so the slot stops watching the scroll
            await StopWatching();
        }
        catch (Exception exp)
        {
            HandleException(exp);
        }
        finally
        {
            isComing = false;
        }
    }

    private Task<Type> LoadPictureType()
    {
        if (pictureTypeLoad is { IsFaulted: false, IsCanceled: false } load)
            return load;

        return pictureTypeLoad = Load();
    }

    private async Task<Type> Load()
    {
        try
        {
            // An AOT build has every assembly in it already
            if (LandingPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync(PictureAssemblies).WaitAsync(PictureLoadTimeout);
            }

            return Type.GetType(PictureTypeName, throwOnError: true)!;
        }
        catch (Exception exp)
        {
            // Here rather than in each slot awaiting it, so a failed download is reported once
            HandleException(exp);
            throw;
        }
    }

    /// <summary>The picture's parameters. Called only once its library is loaded, as it names its types.</summary>
    private Dictionary<string, object?> PictureParameters()
    {
        var pictures = new Bit.Fabric.LandingPage.Diagrams.Components.AppHomePictures(Localizer);

        return new()
        {
            ["Picture"] = Picture switch
            {
                "going-live" => pictures.GoingLive(),
                "protection" => pictures.Protection(),
                _ => pictures.AiDlc()
            },
            ["Dir"] = CurrentDir
        };
    }

    private async Task StopWatching()
    {
        if (nearScreenWatch is null)
            return;

        var watch = nearScreenWatch;
        nearScreenWatch = null;
        await Stop(watch);
    }

    private static async Task Stop(IJSObjectReference watch)
    {
        try
        {
            await watch.InvokeVoidAsync("stop");
            await watch.DisposeAsync();
        }
        catch (JSDisconnectedException) { } // The circuit is gone, and the page's observer with it.
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        isDisposed = true;

        await StopWatching();

        dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
