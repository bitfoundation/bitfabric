using System.Globalization;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

public partial class LicenseBanner
{
    [Inject] private ExtensionLicense License { get; set; } = default!;

    private LicenseNotice? Notice => License.Notice;

    protected override async Task OnInitializedAsync()
    {
        License.Changed += OnLicenseChanged;
        await License.RefreshAsync();
    }

    private async Task GetAsync(string link)
    {
        await Actions.OpenAsync(link);
        License.WaitForLicense();
    }

    private void OnLicenseChanged(LicenseWait? wait)
    {
        switch (wait)
        {
            case LicenseWait.Got:
                Actions.Notify(new(L["The project has its license"], L["bit saved it in the project's bit.json. Commit that file, so your team and CI have it too."], BitColor.Success));
                break;
            case LicenseWait.Refused:
                Actions.Notify(new(L["That license doesn't check out"], L["Run the bit license command from the same page: it says why."], BitColor.Warning));
                break;
            case LicenseWait.NoneCame:
                Actions.Notify(new(L["No license came in 10 minutes"], L["Press the button again once app.bitfabric.co has made it."], BitColor.Warning));
                break;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    private static bool IsUrgent(LicenseNotice notice) => notice.Kind is LicenseNoticeKind.TrialEnded or LicenseNoticeKind.LicenseEnded or LicenseNoticeKind.NoLicense;

    private static string Day(DateTimeOffset? at) => at?.ToLocalTime().ToString("D", CultureInfo.CurrentCulture) ?? "";

    private string TitleOf(LicenseNotice notice) => notice.Kind switch
    {
        LicenseNoticeKind.TrialEnding => L["Your project's free trial ends on {0}.", Day(notice.Ends)],
        LicenseNoticeKind.TrialEnded => L["Your project's free trial has ended."],
        LicenseNoticeKind.LicenseEnding => L["Your project's license ends on {0}.", Day(notice.Ends)],
        LicenseNoticeKind.LicenseInGrace => L["Your project's license ended on {0}.", Day(notice.Ends)],
        LicenseNoticeKind.LicenseEnded => L["Your project's license has ended."],
        _ => L["This project has no license that checks out."]
    };

    private string BodyOf(LicenseNotice notice) => notice.Kind switch
    {
        LicenseNoticeKind.TrialEnding => L["After that, {0} keeps running, but adding a feature, fixing a bug or releasing a new version needs its license. Get it before then by signing in on app.bitfabric.co.", Project.Name],
        LicenseNoticeKind.LicenseEnding => L["Renew it before then on app.bitfabric.co."],
        LicenseNoticeKind.LicenseInGrace => L["bit keeps working until {0}. Renew it on app.bitfabric.co.", Day(notice.WorksUntil)],
        LicenseNoticeKind.LicenseEnded => L["bit's commands stop until it's renewed. Renew it on app.bitfabric.co."],
        _ => L["{0} keeps running, but adding a feature, fixing a bug or releasing a new version needs its license. Get it by signing in on app.bitfabric.co.", Project.Name]
    };

    private string ButtonOf(LicenseNotice notice) => notice.Kind is LicenseNoticeKind.LicenseEnding or LicenseNoticeKind.LicenseInGrace or LicenseNoticeKind.LicenseEnded
        ? L["Renew its license"]
        : L["Get its license"];

    public override void Dispose()
    {
        License.Changed -= OnLicenseChanged;
        base.Dispose();
    }
}
