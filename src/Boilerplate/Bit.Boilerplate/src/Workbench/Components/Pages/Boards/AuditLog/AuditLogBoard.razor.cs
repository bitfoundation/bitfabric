using Boilerplate.Workbench.Components.Pages.Audit;

namespace Boilerplate.Workbench.Components.Pages.Boards.AuditLog;

/// <summary>
/// How the activity log is designed: what a row holds, the three places it shows in, each told on its Workbench pages
/// (BoardFlow), the new sign-in alert, what it adds to GDPR, how it is stored, the Resource_Action_Scope rule of feature
/// names, and the decisions.
/// </summary>
public partial class AuditLogBoard
{
    private static readonly WorkbenchScenario desktop = new() { Device = "laptop-hidpi", Culture = "en-US" };
    private static readonly WorkbenchScenario phone = new() { Culture = "en-US" };

    private static readonly BoardNumber[] Numbers =
    [
        new("3", "جا برای دیدن"),
        new("2", "Feature تازه"),
        new("3", "نامِ درست‌شده"),
        new("365", "روز نگه‌داری")
    ];

    private static BoardFlowScreen[] MineScreens =>
    [
        new("all", "activity-mine", "همه‌ی کارهای من، روز به روز", phone),
        new("security", "activity-mine", "ورودها، ورودِ ناموفق و کارِ دیگران روی حسابم", phone, """{"audit-mine":{"Filter":"security"}}""")
    ];

    private static BoardFlowLink[] MineLinks => [new("all", "security", "Sign-ins and security")];

    private static BoardFlowScreen[] AdminScreens =>
    [
        new("log", "activity-log", "کارهای همه در tenant جاری، با فیلتر", desktop),
        new("row", "activity-log", "جزئیات یک ردیف: قبل و بعدِ هر فیلد", desktop, """{"audit-log":{"SelectedId":1}}""")
    ];

    private static BoardFlowLink[] AdminLinks => [new("log", "row", "کلیک روی ردیف")];

    private static BoardFlowScreen[] ProductScreens =>
    [
        new("grid", "product-history", "دکمه‌ی History روی هر ردیف", desktop),
        new("panel", "product-history", "همه‌ی تغییرهای Model 3، تازه‌ترین بالا", desktop, """{"audit-products":{"HistoryId":"p-model3"}}"""),
        new("log", "activity-log", "همان ردیف‌ها در گزارش فعالیت", desktop, """{"audit-log":{"ItemId":"p-model3","ItemTitle":"Model 3"}}"""),
        new("none", "product-history", "بدون Audit_View، دکمه‌ی History نیست", desktop.WithSwitch(ProductHistoryPage.AccessSwitch, ProductHistoryPage.NoAuditAccess))
    ];

    private static BoardFlowLink[] ProductLinks =>
    [
        new("grid", "panel", "History"),
        new("panel", "log", "Show in activity log"),
        new("grid", "none", "بدون Audit_View")
    ];
}
