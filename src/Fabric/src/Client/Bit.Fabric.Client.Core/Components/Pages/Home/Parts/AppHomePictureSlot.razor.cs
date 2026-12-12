using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

/// <summary>
/// One of /features' (and /contents') three pictures. They come from libraries of their own (Bit.Fabric.Client.Diagrams,
/// bit Blow and bit Bmotion), and downloading, rendering and animating them costs a phone seconds of its main thread on
/// WebAssembly, so a picture is brought in only once its band comes near the screen, and only this slot renders for it: the
/// page around it, hundreds of components, doesn't render again. Until then, or if the libraries never arrive, the page's
/// plain list of the same words (<see cref="ChildContent"/>) is what shows, which is also what search engines read and, once
/// the picture is there, what a screen reader does. Nothing here names a type of those libraries outside the methods that
/// run once they are loaded, which the browser would otherwise resolve first.
/// </summary>
public partial class AppHomePictureSlot
{
    private const string PictureTypeName = "Bit.Fabric.Client.Diagrams.Components.AppHomePictureView, Bit.Fabric.Client.Diagrams";

    private static readonly string[] PictureAssemblies = ["Bit.Fabric.Client.Diagrams.wasm", "Bit.Blow.wasm", "Bit.Bmotion.wasm"];

    /// <summary>How far ahead of the screen a picture starts coming in, so it is usually there by the time it is seen.</summary>
    private static readonly IntersectionObserverOptions NearScreen = new() { RootMargin = "400px 0px" };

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
    private ButilSubscription? nearScreenWatch;
    private bool isComing;
    private bool isDisposed;
    private Type? pictureType;
    private Dictionary<string, object?>? pictureParameters;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        nearScreenWatch = await host.ObserveIntersection(JSRuntime, OnIntersection, NearScreen);
    }

    private void OnIntersection(IntersectionObserverEntry[] entries)
    {
        if (isComing || entries.Any(entry => entry.IsIntersecting) is false)
            return;

        isComing = true;
        _ = InvokeAsync(BringIn);
    }

    /// <summary>
    /// Brings the picture in. A download that fails leaves the plain list in its place and says nothing: the visitor has lost
    /// only an animation.
    /// </summary>
    private async Task BringIn()
    {
        try
        {
            var type = await LoadPictureType();

            if (isDisposed)
                return;

            pictureParameters = PictureParameters();
            pictureType = type;
            StateHasChanged();

            // The picture is in for good, so the slot stops watching the scroll
            await StopWatching();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            isComing = false;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private Task<Type> LoadPictureType()
    {
        if (pictureTypeLoad is { IsFaulted: false, IsCanceled: false } load)
            return load;

        return pictureTypeLoad = Load();

        async Task<Type> Load()
        {
            // An AOT build has every assembly in it already
            if (AppPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync(PictureAssemblies);
            }

            return Type.GetType(PictureTypeName, throwOnError: true)!;
        }
    }

    /// <summary>The picture's parameters. Called only once its library is loaded, as it names its types.</summary>
    private Dictionary<string, object?> PictureParameters()
    {
        var pictures = new Bit.Fabric.Client.Diagrams.Components.AppHomePictures(Localizer);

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
        await watch.DisposeAsync();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        isDisposed = true;

        await StopWatching();

        await base.DisposeAsync(disposing);
    }
}
