using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantBrandSettings
{
    [AutoInject] private ITenantController tenantController = default!;
    [AutoInject] private IAttachmentController attachmentController = default!;

    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    /// <summary>Hands over the tenant as the server stores it after a change.</summary>
    [Parameter] public EventCallback<TenantDto> OnChanged { get; set; }

    private static readonly string[] presets = [.. BitAccentColorSwitcher.DefaultAccents.Select(accent => accent.Color)];

    private string? accentColor;
    private bool isUploadingLogo;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        accentColor = StoredColor;
    }

    /// <summary>Without a color of its own a tenant has the app's, the first the accent color switcher offers.</summary>
    private string StoredColor => Tenant.AccentColor ?? presets[0];

    private static bool IsSameColor(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private async Task SaveAccentColor(string? color)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        TenantDto request = new();
        Tenant.Patch(request);
        request.AccentColor = color;

        try
        {
            var updated = await tenantController.Update(request, CurrentCancellationToken);

            await OnChanged.InvokeAsync(updated);

            accentColor = StoredColor;
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }
    }

    private async Task<string?> GetLogoUploadUrl()
    {
        await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken);

        return new Uri(AbsoluteServerAddress, $"api/v1/Attachment/UploadTenantLogo?culture={CultureInfo.CurrentUICulture.Name}").ToString();
    }

    private async Task<Dictionary<string, string>> GetLogoUploadHeaders()
    {
        var accessToken = await AuthManager.GetFreshAccessToken(requestedBy: nameof(BitFileUpload));

        return new() { { "Authorization", $"Bearer {accessToken}" } };
    }

    private async Task OnLogoChanged()
    {
        isUploadingLogo = false;

        if (await tenantController.GetCurrentTenant(CurrentCancellationToken) is not { } updated) return;

        await OnChanged.InvokeAsync(updated);
    }

    private void OnLogoFailed(BitFileInfo file)
    {
        isUploadingLogo = false;
        SnackBarService.Error(string.IsNullOrWhiteSpace(file.Message) ? Localizer[nameof(AppStrings.FileUploadFailed)] : file.Message);
    }

    private async Task RemoveLogo()
    {
        if (isUploadingLogo || await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        isUploadingLogo = true;

        try
        {
            await attachmentController.DeleteTenantLogo(CurrentCancellationToken);
            await OnLogoChanged();
        }
        finally
        {
            isUploadingLogo = false;
        }
    }
}
