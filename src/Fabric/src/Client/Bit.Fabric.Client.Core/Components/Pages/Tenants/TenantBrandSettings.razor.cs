using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Tenants;

public partial class TenantBrandSettings
{
    [AutoInject] private ITenantController tenantController = default!;
    [AutoInject] private IAttachmentController attachmentController = default!;

    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    /// <summary>Hands over the team as the server stores it after a change.</summary>
    [Parameter] public EventCallback<TenantDto> OnChanged { get; set; }

    private string? accentColor;
    private string? websiteUrl;
    private bool isUploadingLogo;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        accentColor = Tenant.AccentColor;
        websiteUrl = Tenant.WebsiteUrl;
    }

    private string? EnteredWebsite => string.IsNullOrWhiteSpace(websiteUrl) ? null : websiteUrl.Trim();

    private async Task SaveAccentColor(string? color)
    {
        if (await Save(request => request.AccentColor = color))
        {
            accentColor = Tenant.AccentColor;
        }
    }

    private async Task SaveWebsite()
    {
        if (await Save(request => request.WebsiteUrl = EnteredWebsite))
        {
            websiteUrl = Tenant.WebsiteUrl;
        }
    }

    private async Task<bool> Save(Action<TenantDto> change)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return false;

        TenantDto request = new();
        Tenant.Patch(request);
        change(request);

        try
        {
            await OnChanged.InvokeAsync(await tenantController.Update(request, CurrentCancellationToken));

            SnackBarService.Success(Localizer[nameof(AppStrings.TenantSaved)]);

            return true;
        }
        catch (ResourceValidationException exp)
        {
            SnackBarService.Error(string.Join(Environment.NewLine, exp.Payload.Details.SelectMany(detail => detail.Errors).Select(error => error.Message)));
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }

        return false;
    }

    private Task<string?> GetLogoUploadUrl()
        => Task.FromResult<string?>(new Uri(AbsoluteServerAddress, $"api/v1/Attachment/UploadTeamLogo?culture={CultureInfo.CurrentUICulture.Name}").ToString());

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
        if (isUploadingLogo) return;

        isUploadingLogo = true;

        try
        {
            await attachmentController.DeleteTeamLogo(CurrentCancellationToken);
            await OnLogoChanged();
        }
        finally
        {
            isUploadingLogo = false;
        }
    }
}
