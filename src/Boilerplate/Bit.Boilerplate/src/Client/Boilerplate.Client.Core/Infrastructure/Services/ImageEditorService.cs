//+:cnd:noEmit
using System.Net.Http.Headers;
//#if (offlineDb == true)
using Bit.Bmage;
//#endif
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Boilerplate.Client.Core.Infrastructure.Services;

public partial class ImageEditorService
{
    [AutoInject] private HttpClient httpClient = default!;
    //#if (offlineDb == true)
    [AutoInject] private IJSRuntime jsRuntime = default!;
    //#endif
    [AutoInject] private BitModalService modalService = default!;
    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    //#if (offlineDb == true)
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    //#endif

    public async Task<ImageEditorResult> Edit(string imageUrl, string fileName, double? cropAspectRatio, int minWidth, int minHeight)
    {
        await LoadAssemblies();

        return await ShowEditor(imageUrl, fileName, cropAspectRatio, minWidth, minHeight);
    }

    //#if (offlineDb == true)
    /// <summary>
    /// Makes a photo small enough to keep on the device and to send, and removes what the camera wrote into it, such as where
    /// it was taken.
    /// </summary>
    public async Task<ImageEditorResult> Shrink(Stream image, string fileName, CancellationToken cancellationToken)
    {
        await LoadAssemblies();

        return await ShrinkImage(image, fileName, cancellationToken);
    }
    //#endif

    public async Task<string?> Upload(ImageEditorResult result, string uploadUrl, CancellationToken cancellationToken)
    {
        using var file = new ByteArrayContent(result.Content!);
        file.Headers.ContentType = new MediaTypeHeaderValue(result.ContentType!);

        using var content = new MultipartFormDataContent { { file, "file", result.FileName! } };

        using var response = await httpClient.PostAsync(uploadUrl, content, cancellationToken);

        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        return string.IsNullOrEmpty(responseText) ? null : responseText;
    }

    private async Task LoadAssemblies()
    {
        if (AppPlatform.IsAot is false)
        {
            await lazyAssemblyLoader.LoadAssembliesAsync(["Bit.Bmage.wasm", "Bit.Bmage.Blazor.wasm"]);
        }
    }

    //#if (offlineDb == true)
    private async Task<ImageEditorResult> ShrinkImage(Stream image, string fileName, CancellationToken cancellationToken)
    {
        await using var services = new ServiceCollection().AddSingleton(jsRuntime).AddBitBmageServices().BuildServiceProvider();

        // Read before anything else: on Blazor Server, a call to the browser waits forever behind a stream nobody reads.
        using MemoryStream photo = new();
        await image.CopyToAsync(photo, cancellationToken);
        photo.Position = 0;

        try
        {
            // The browser scales the photo down as it opens it, far faster than .NET code in the browser would
            using var original = await services.GetRequiredService<BmageImageLoader>().LoadAsync(BmageImageSource.FromStream(photo, fileName),
                new BmageDecodeOptions { MaxSize = new(1920, 1920) }, cancellationToken);

            using var shrunk = await BmageImagePipeline.Create().MaxSize(1920, 1920).ExecuteAsync(original);

            var encoded = await services.GetRequiredService<BmageImageExporter>().EncodeWithFallbackAsync(shrunk, [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
                new BmageImageExportOptions { Quality = 0.82 }, cancellationToken);

            return new(ImageEditorOutcome.Edited, encoded.Data, encoded.MimeType, Path.ChangeExtension(fileName, encoded.Extension));
        }
        catch (BmageImageException exp)
        {
            throw new BadRequestException(localizer[nameof(AppStrings.OfflineTodoPhotoCouldNotBeOpened), fileName], exp);
        }
    }
    //#endif

    private async Task<ImageEditorResult> ShowEditor(string imageUrl, string fileName, double? cropAspectRatio, int minWidth, int minHeight)
    {
        TaskCompletionSource<ImageEditorResult> tcs = new();
        BitModalReference? modalReference = null;

        void Complete(ImageEditorResult result)
        {
            tcs.TrySetResult(result);
            modalReference?.Close();
        }

        Dictionary<string, object> modalComponentParameters = new()
        {
            { nameof(ImageEditorModal.ImageUrl), imageUrl },
            { nameof(ImageEditorModal.FileName), fileName },
            { nameof(ImageEditorModal.MinWidth), minWidth },
            { nameof(ImageEditorModal.MinHeight), minHeight },
            { nameof(ImageEditorModal.OnResult), (Action<ImageEditorResult>)Complete }
        };

        if (cropAspectRatio is not null)
        {
            modalComponentParameters.Add(nameof(ImageEditorModal.CropAspectRatio), cropAspectRatio.Value);
        }

        var modalParameters = new BitModalParameters
        {
            TitleAriaId = "image-editor-title",
            OnDismiss = EventCallback.Factory.Create<MouseEventArgs>(this, () => Complete(ImageEditorResult.Cancelled))
        };

        modalReference = await modalService.Show<ImageEditorModal>(modalComponentParameters, modalParameters);

        return await tcs.Task;
    }
}

public enum ImageEditorOutcome
{
    Cancelled,
    Edited,
    KeepOriginal
}

public record ImageEditorResult(ImageEditorOutcome Outcome, byte[]? Content = null, string? ContentType = null, string? FileName = null)
{
    public static ImageEditorResult Cancelled { get; } = new(ImageEditorOutcome.Cancelled);

    public static ImageEditorResult KeepOriginal { get; } = new(ImageEditorOutcome.KeepOriginal);
}
