using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Products;

/// <summary>
/// A product's pictures on its form: adding several at once, choosing the main one, their order, their alt texts and removing
/// them. A picture is uploaded as soon as it's picked, and becomes the product's once the form is saved.
/// </summary>
public partial class ProductPicturesCard
{
    private const string CardId = "product-pictures";

    [AutoInject] private ImageEditorService imageEditorService = default!;

    /// <summary>In the order the store shows them. Changed in place.</summary>
    [Parameter, EditorRequired] public List<ProductImageDto> Images { get; set; } = default!;

    [Parameter] public EventCallback ImagesChanged { get; set; }

    /// <summary>Lets the form wait with Save until every picture has arrived.</summary>
    [Parameter] public EventCallback<bool> IsUploadingChanged { get; set; }

    private Guid? selectedId;
    private BitFileUpload fileUploadRef = default!;
    private readonly List<(Guid Id, string FileId, string? PreviewUrl)> uploading = [];

    private bool IsUploading => uploading.Count > 0;

    private bool HasPictures => Images.Count > 0 || IsUploading;

    private ProductImageDto? Selected => Images.FirstOrDefault(image => image.Id == selectedId) ?? Images.FirstOrDefault();

    private string NameOf(ProductImageDto image) => string.IsNullOrWhiteSpace(image.AltText) ? Localizer[nameof(AppStrings.ProductPictureNumber), Images.IndexOf(image) + 1] : image.AltText;

    private Task Browse() => IsUploading ? Task.CompletedTask : fileUploadRef.Browse();

    private async Task MakeMain(ProductImageDto image)
    {
        Images.Remove(image);
        Images.Insert(0, image);

        await ImagesChanged.InvokeAsync();
    }

    private async Task Remove(ProductImageDto image)
    {
        Images.Remove(image);
        selectedId = null;

        await ImagesChanged.InvokeAsync();
    }

    private async Task HandleOnFilesChange(BitFileInfo[] files)
    {
        if (files.All(file => file.Status is BitFileUploadStatus.Pending or BitFileUploadStatus.NotAllowed) is false) return;

        BitFileInfo[] picked = [.. files.Where(file => file.Status is BitFileUploadStatus.Pending && file.PreviewUrl is not null)];

        // One picture opens in the editor, to crop or turn it first; several go up as they are.
        if (picked is [var single])
        {
            await EditAndUpload(single);
            return;
        }

        foreach (var file in picked)
        {
            await Upload(file);
        }
    }

    private async Task EditAndUpload(BitFileInfo file)
    {
        var result = await imageEditorService.Edit(file.PreviewUrl!, file.Name, cropAspectRatio: null, minWidth: 512, minHeight: 512);

        if (result.Outcome is ImageEditorOutcome.KeepOriginal)
        {
            await Upload(file);
            return;
        }

        await fileUploadRef.Reset();

        if (result.Outcome is not ImageEditorOutcome.Edited) return;

        var id = Guid.CreateSequentialGuid();
        await SetUploading(() => uploading.Add((id, file.FileId, null)));

        try
        {
            var altText = await imageEditorService.Upload(result, $"api/v1/Attachment/UploadProductImage/{id}", CurrentCancellationToken);
            await Add(id, altText);
        }
        finally
        {
            await SetUploading(() => uploading.RemoveAll(upload => upload.Id == id));
        }
    }

    private async Task Upload(BitFileInfo file)
    {
        var id = Guid.CreateSequentialGuid();
        await SetUploading(() => uploading.Add((id, file.FileId, file.PreviewUrl)));

        await fileUploadRef.Upload(file, GetUploadUrl(id));
    }

    private async Task HandleOnUploadComplete(BitFileInfo file)
    {
        var upload = uploading.FirstOrDefault(upload => upload.FileId == file.FileId);
        if (upload.Id == default) return;

        await Add(upload.Id, file.Message);
        await SetUploading(() => uploading.Remove(upload));
    }

    private async Task HandleOnUploadFailed(BitFileInfo file)
    {
        await SetUploading(() => uploading.RemoveAll(upload => upload.FileId == file.FileId));
        SnackBarService.Error(string.IsNullOrWhiteSpace(file.Message) ? Localizer[nameof(AppStrings.FileUploadFailed)] : file.Message);
    }

    private void HandleOnInvalid(BitFileInfo[] files)
    {
        SnackBarService.Error(files[0].Message ?? Localizer[nameof(AppStrings.FileUploadFailed)]);
    }

    private async Task Add(Guid id, string? altText)
    {
        Images.Add(new() { Id = id, AltText = string.IsNullOrWhiteSpace(altText) ? null : altText });
        selectedId = id;

        await ImagesChanged.InvokeAsync();
    }

    private async Task SetUploading(Action change)
    {
        change();
        StateHasChanged();

        await IsUploadingChanged.InvokeAsync(IsUploading);
    }

    private string GetUploadUrl(Guid id)
    {
        var uploadUrl = new Uri(AbsoluteServerAddress, $"/api/v1/Attachment/UploadProductImage/{id}").ToString();

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            uploadUrl += $"?culture={CultureInfo.CurrentUICulture.Name}"; // To have localized error messages from the server (if any).
        }

        return uploadUrl;
    }

    private async Task<Dictionary<string, string>> GetUploadRequestHeaders()
    {
        var accessToken = await AuthManager.GetFreshAccessToken(requestedBy: nameof(BitFileUpload));

        return new() { { "Authorization", $"Bearer {accessToken}" } };
    }
}
