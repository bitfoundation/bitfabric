//+:cnd:noEmit
using Boilerplate.Shared.Features.Chatbot;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>
/// Management > Support requests (SupportRequests_Manage): what people asked a person for in the AI chat, the unanswered
/// first. A row opens in a panel, where it's read whole and answered (See SupportRequestPanel).
/// </summary>
public partial class SupportRequestsPage
{
    [AutoInject] private IChatbotController chatbotController = default!;

    //#if (multitenant == true)
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    //#endif
    private SupportRequestDto? selected;
    private BitDataGrid<SupportRequestDto>? dataGrid;
    private AuditListStatus status = AuditListStatus.Loading;

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    private string SubtitleText
    {
        get
        {
            //#if (multitenant == true)
            if (CurrentTenant?.DisplayName is { } tenant)
                return Localizer[nameof(AppStrings.SupportRequestsOfTenantSubtitle), tenant];

            //#endif
            return Localizer[nameof(AppStrings.SupportRequestsSubtitle)];
        }
    }

    private string StatusText(SupportRequestDto request) => Localizer[request.IsAnswered ? nameof(AppStrings.SupportRequestAnswered) : nameof(AppStrings.SupportRequestNotAnswered)];

    private async Task<BitDataGridReadResult<SupportRequestDto>> LoadRequests(BitDataGridReadRequest request)
    {
        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                status = AuditListStatus.Failed;
                return new([], 0);
            }

            var query = new ODataQuery
            {
                Top = request.Take,
                Skip = request.Skip,
                OrderBy = $"{nameof(SupportRequestDto.IsAnswered)},{nameof(SupportRequestDto.CreatedOn)} desc"
            };

            var page = await chatbotController.WithQuery(query.ToString()).GetSupportRequests(request.CancellationToken);

            status = page.TotalCount == 0 ? AuditListStatus.Empty : AuditListStatus.Ready;

            return new(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            status = AuditListStatus.Failed;
            return new([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async Task Refresh()
    {
        status = AuditListStatus.Loading;

        await dataGrid!.RefreshAsync();
    }
}
