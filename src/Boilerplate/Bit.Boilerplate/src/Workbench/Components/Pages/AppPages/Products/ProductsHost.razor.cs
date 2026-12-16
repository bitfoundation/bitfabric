using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products;

/// <summary>
/// Hosts the app's Products page on the activity log's sample catalog (See WorkbenchProductController), with a product's
/// history from its sample rows. The Access switch signs the user in without Audit_View, and the History switch opens
/// Model 3's history. Show in activity log opens the Workbench's activity log on that product.
/// </summary>
public partial class ProductsHost
{
    public const string AccessSwitch = "access";
    public const string NoAuditAccess = "none";
    public const string HistorySwitch = "history";

    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    private bool isReady;
    private IDisposable? linkHandler;
    private (Task<AuthenticationState> Source, bool CanSeeHistory, Task<AuthenticationState> State)? authentication;

    private bool CanSeeHistory => Scenario.GetSwitch(AccessSwitch) is not NoAuditAccess;

    private bool IsHistoryOpen => Scenario.GetSwitch(HistorySwitch) is ActivityLogHost.Open;

    private static (Guid Id, string Name, string Category, decimal Price) HistoryProduct => AuditSampleRows.Products[0];

    /// <summary>The view's sign-in, without Audit_View for the Access switch: the app reads features from the user's claims.</summary>
    private Task<AuthenticationState> UserAuthenticationState
    {
        get
        {
            if (authentication is not { } current || current.Source != AuthenticationStateTask || current.CanSeeHistory != CanSeeHistory)
            {
                authentication = current = (AuthenticationStateTask, CanSeeHistory, CanSeeHistory ? AuthenticationStateTask : WithoutAuditView(AuthenticationStateTask));
            }

            return current.State;
        }
    }

    private static async Task<AuthenticationState> WithoutAuditView(Task<AuthenticationState> source)
    {
        var user = (await source).User;

        return new(new ClaimsPrincipal(new ClaimsIdentity(user.Claims.Where(claim => (claim.Type is AppClaimTypes.FEATURES && claim.Value is AppFeatures.Management.Audit_View) is false),
            user.Identity?.AuthenticationType, ClaimTypes.Name, ClaimTypes.Role)));
    }

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        linkHandler = appLinks.Add(FollowActivityLogLink);

        isReady = true;
    }

    /// <summary>Show in activity log opens the Workbench's activity log on the item its address names.</summary>
    private Func<Task>? FollowActivityLogLink(Uri target)
    {
        if (CultureSegmentRegex().Replace(target.AbsolutePath, string.Empty).TrimEnd('/').Equals(PageUrls.ActivityLog, StringComparison.OrdinalIgnoreCase) is false)
            return null;

        var itemId = AppQueryStringCollection.Parse(target.Query).GetValueOrDefault(AuditText.ItemIdQueryKey)?.ToString();

        return () =>
        {
            NavigationManager.NavigateTo(WorkbenchUrls.Preview(ActivityLogHost.PageKey, (Scenario with { Switches = null }).WithSwitch(ActivityLogHost.ItemSwitch, ActivityLogHost.SwitchValueOf(itemId)), PaneId));
            return Task.CompletedTask;
        };
    }

    private async Task CloseHistory(bool isOpen)
    {
        if (isOpen is false)
        {
            await ReportScenario(Scenario.WithSwitch(HistorySwitch, null));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        linkHandler?.Dispose();

        await base.DisposeAsync();
    }

    /// <summary>The culture segment the app's routes may start with, such as /fa-IR/activity-log.</summary>
    [GeneratedRegex("^/[a-z]{2}-[A-Z]{2}(?=/|$)")]
    private static partial Regex CultureSegmentRegex();
}
