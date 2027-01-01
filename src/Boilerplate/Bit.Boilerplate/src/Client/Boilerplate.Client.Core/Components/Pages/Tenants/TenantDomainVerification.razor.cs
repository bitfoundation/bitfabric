using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantDomainVerification
{
    [AutoInject] private Clipboard clipboard = default!;

    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    /// <summary>
    /// Asks the server to look the TXT record up: TenantController.VerifyDomain for the current tenant, TenantManagementController's for any.
    /// </summary>
    [Parameter, EditorRequired] public Func<CancellationToken, Task<TenantDto>> Verify { get; set; } = default!;

    [Parameter] public EventCallback<TenantDto> OnVerified { get; set; }

    private string? copied;

    private string Message => Tenant.DomainRecordMissingSince is { } missingSince
        ? Localizer[nameof(AppStrings.TenantDomainRecordMissing), Tenant.Domain!, TimeZoneService.ToLocalTime(missingSince + TenantDto.DomainRecordGracePeriod).ToString("D")]
        : Localizer[nameof(AppStrings.TenantDomainAddTxtRecord), Tenant.Domain!];

    private (string Label, string Value)[] Record =>
    [
        (Localizer[nameof(AppStrings.TenantDomainRecordName)], Tenant.GetDomainVerificationRecordName()!),
        (Localizer[nameof(AppStrings.TenantDomainRecordValue)], Tenant.DomainVerificationToken!)
    ];

    private async Task VerifyDomain()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        try
        {
            var verified = await Verify(CurrentCancellationToken);

            SnackBarService.Success(Localizer[nameof(AppStrings.TenantDomainVerifiedMessage), verified.Domain!]);

            await OnVerified.InvokeAsync(verified);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
    }

    private async Task Copy(string value)
    {
        await clipboard.WriteText(value);

        copied = value;
        StateHasChanged();

        await Task.Delay(1000);

        copied = null;
        StateHasChanged();
    }
}
