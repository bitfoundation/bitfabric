using static Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems.DesignSystemStatus;

[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems.DesignSystemCompleteness))]

namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>
/// How complete each bit BlazorUI component the app draws is in each design system, which the Theme page's Design systems tab
/// shows. Each design system's step keeps its column true here, and hot reload shows an edit at once (<see cref="ClearCache"/>).
/// A component without a counterpart in a design system is checked against the guidelines that govern it there.
/// </summary>
public static class DesignSystemCompleteness
{
    public const string Fluent2Key = "fluent2";

    public const string MaterialKey = "material";

    public const string GlassKey = "glass";

    private const string Fluent2ApiIssue = "https://github.com/bitfoundation/bitplatform/issues/15818";

    private const string MaterialAccentIssue = "https://github.com/bitfoundation/bitplatform/issues/15825";

    private const string MaterialFloatingLabelIssue = "https://github.com/bitfoundation/bitplatform/issues/15826";

    private const string MaterialTonalIssue = "https://github.com/bitfoundation/bitplatform/issues/15827";

    private const string MaterialProgressIssue = "https://github.com/bitfoundation/bitplatform/issues/15828";

    private const string MaterialApiIssue = "https://github.com/bitfoundation/bitplatform/issues/15831";

    private static IReadOnlyList<DesignSystemComponent>? components;

    public static IReadOnlyList<DesignSystemColumn> Columns { get; } =
    [
        new(Fluent2Key, "Fluent 2", "https://fluent2.microsoft.design/", "Fluent UI React v9"),
        new(MaterialKey, "Material 3 Expressive", "https://m3.material.io/"),
        new(GlassKey, "Glass", "https://developer.apple.com/design/human-interface-guidelines/")
    ];

    /// <summary>The rows, in the order of the Theme page's tabs.</summary>
    public static IReadOnlyList<DesignSystemComponent> Components => components ??= Build();

    /// <summary>Called by hot reload after it applies an edit (<see cref="System.Reflection.Metadata.MetadataUpdateHandlerAttribute"/>).</summary>
    public static void ClearCache(Type[]? updatedTypes) => components = null;

    // The components only, not what draws nothing of its own, such as BitStack, BitParams or BitVirtualize.
    private static IReadOnlyList<DesignSystemComponent> Build() =>
    [
        new("BitButton", "buttons",
            new(Partial, Fluent("button"), Storybook("components-button-button")),
            new(Workaround, Material("buttons"), Issue: MaterialTonalIssue),
            new(NotStarted, Hig("buttons"))),
        new("BitActionButton", "buttons",
            new(Workaround, Fluent("button"), Storybook("components-button-button"), Issue: Fluent2ApiIssue),
            new(Partial, Material("buttons")),
            new(NotStarted, Hig("buttons"))),
        new("BitToggleButton", "buttons",
            new(Partial, Fluent("button"), Storybook("components-button-togglebutton")),
            new(Partial, Material("buttons")),
            new(NotStarted, Hig("toggles"))),

        new("BitTextField", "inputs",
            new(Workaround, Fluent("input"), Storybook("components-input"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("text-fields"), Issue: MaterialFloatingLabelIssue),
            new(NotStarted, Hig("text-fields"))),
        new("BitSearchBox", "inputs",
            new(Partial, Fluent("searchbox"), Storybook("components-searchbox")),
            new(Partial, Material("search")),
            new(NotStarted, Hig("search-fields"))),
        new("BitNumberField", "inputs",
            new(Partial, Fluent("spin"), Storybook("components-spinbutton")),
            new(Partial, Material("text-fields")),
            new(NotStarted, Hig("steppers"))),
        new("BitOtpInput", "inputs",
            new(NotStarted, Fluent("input"), Storybook("components-input")),
            new(NotStarted, Material("text-fields")),
            new(NotStarted, Hig("digit-entry-views"))),
        new("BitDropdown", "inputs",
            new(Partial, Fluent("dropdown"), Storybook("components-dropdown")),
            new(Partial, Material("menus")),
            new(NotStarted, Hig("pop-up-buttons"))),
        new("BitCheckbox", "inputs",
            new(Partial, Fluent("checkbox"), Storybook("components-checkbox")),
            new(Partial, Material("checkbox")),
            new(NotStarted, Hig("toggles"))),
        new("BitChoiceGroup", "inputs",
            new(Partial, Fluent("radiogroup"), Storybook("components-radiogroup")),
            new(Partial, Material("radio-button")),
            new(NotStarted, Hig("toggles"))),
        new("BitToggle", "inputs",
            new(Partial, Fluent("switch"), Storybook("components-switch")),
            new(Workaround, Material("switch"), Issue: MaterialApiIssue),
            new(NotStarted, Hig("toggles"))),
        new("BitFileUpload", "inputs",
            new(NotStarted, Fluent("button"), Storybook("components-button-button")),
            new(NotStarted, Material("buttons")),
            new(NotStarted, Hig("file-management"))),

        new("BitDatePicker", "pickers",
            new(Partial, Storybook("compat-components-datepicker")),
            new(Partial, Material("date-pickers")),
            new(NotStarted, Hig("pickers"))),
        new("BitColorPicker", "pickers",
            new(NotStarted, Storybook("components-colorpicker")),
            new(NotStarted, MaterialPage("styles/color/roles")),
            new(NotStarted, Hig("color-wells"))),

        new("BitBasicList", "lists",
            new(NotStarted, Fluent("list"), Storybook("components-list")),
            new(NotStarted, Material("lists")),
            new(NotStarted, Hig("lists-and-tables"))),
        new("BitCarousel", "lists",
            new(NotStarted, Fluent("carousel"), Storybook("components-carousel-carousel")),
            new(NotStarted, Material("carousel")),
            new(NotStarted, Hig("page-controls"))),

        new("BitPivot", "navs",
            new(Partial, Fluent("tablist"), Storybook("components-tablist")),
            new(Partial, Material("tabs")),
            new(NotStarted, Hig("segmented-controls"))),
        new("BitNavBar", "navs",
            new(NotStarted, Fluent("tablist"), Storybook("components-tablist")),
            new(Workaround, Material("navigation-bar"), Issue: MaterialApiIssue),
            new(NotStarted, Hig("tab-bars"))),
        new("BitDropMenu", "navs",
            new(Partial, Fluent("menu"), Storybook("components-menu-menu")),
            new(Partial, Material("menus")),
            new(NotStarted, Hig("pull-down-buttons"))),

        new("BitMessage", "notifications",
            new(Partial, Fluent("messagebar"), Storybook("components-messagebar")),
            new(Partial, MaterialPage("styles/color/roles")),
            new(NotStarted, Hig("feedback"))),
        new("BitTag", "notifications",
            new(Partial, Fluent("tag"), Storybook("components-tag-tag")),
            new(Partial, Material("chips")),
            new(NotStarted, Hig("token-fields"))),
        new("BitPersona", "notifications",
            new(NotStarted, Fluent("persona"), Storybook("components-persona")),
            new(Partial, Material("lists")),
            new(NotStarted, Hig("lists-and-tables"))),
        new("BitEmptyState", "notifications",
            new(NotStarted, FluentPage("content-design/")),
            new(NotStarted, MaterialPage("foundations/content-design/overview")),
            new(NotStarted, Hig("writing"))),
        new("BitSnackBar", "notifications",
            new(Partial, Fluent("toast"), Storybook("components-toast")),
            new(Workaround, Material("snackbar"), Issue: MaterialApiIssue),
            new(NotStarted, Hig("feedback"))),

        new("BitProgress", "progress",
            new(Partial, Fluent("progressbar"), Storybook("components-progressbar")),
            new(Workaround, Material("progress-indicators"), Issue: MaterialProgressIssue),
            new(NotStarted, Hig("progress-indicators"))),
        new("BitShimmer", "progress",
            new(Partial, Fluent("skeleton"), Storybook("components-skeleton")),
            new(Partial, Material("loading-indicator")),
            new(NotStarted, Hig("loading"))),
        new("BitEllipsisLoading", "progress",
            new(NotStarted, Fluent("spinner"), Storybook("components-spinner")),
            new(NotStarted, Material("loading-indicator")),
            new(NotStarted, Hig("progress-indicators"))),
        new("BitRingLoading", "progress",
            new(NotStarted, Fluent("spinner"), Storybook("components-spinner")),
            new(NotStarted, Material("loading-indicator")),
            new(NotStarted, Hig("progress-indicators"))),
        new("BitRippleLoading", "progress",
            new(NotStarted, Fluent("spinner"), Storybook("components-spinner")),
            new(NotStarted, Material("loading-indicator")),
            new(NotStarted, Hig("progress-indicators"))),
        new("BitRollingSquareLoading", "progress",
            new(NotStarted, Fluent("spinner"), Storybook("components-spinner")),
            new(NotStarted, Material("loading-indicator")),
            new(NotStarted, Hig("progress-indicators"))),

        new("BitCard", "surfaces",
            new(Partial, Fluent("card"), Storybook("components-card-card")),
            new(Partial, Material("cards")),
            new(NotStarted, Hig("boxes"))),
        new("BitAccordion", "surfaces",
            new(NotStarted, Fluent("accordion"), Storybook("components-accordion")),
            new(NotStarted, Material("lists")),
            new(NotStarted, Hig("disclosure-controls"))),
        new("BitDialog", "surfaces",
            new(Partial, Fluent("dialog"), Storybook("components-dialog")),
            new(Partial, Material("dialogs")),
            new(NotStarted, Hig("alerts"))),
        new("BitModal", "surfaces",
            new(NotStarted, Fluent("dialog"), Storybook("components-dialog")),
            new(Partial, Material("dialogs")),
            new(NotStarted, Hig("sheets"))),
        new("BitPanel", "surfaces",
            new(NotStarted, Fluent("drawer"), Storybook("components-drawer")),
            new(Partial, Material("side-sheets")),
            new(NotStarted, Hig("sheets"))),

        new("BitText", "utilities",
            new(NotStarted, Fluent("text"), Storybook("components-text")),
            new(Partial, MaterialPage("styles/typography/overview")),
            new(NotStarted, Hig("typography"))),
        new("BitLabel", "utilities",
            new(Complete, Fluent("label"), Storybook("components-label")),
            new(Partial, MaterialPage("styles/typography/applying-type")),
            new(NotStarted, Hig("labels"))),
        new("BitLink", "utilities",
            new(Partial, Fluent("link"), Storybook("components-link")),
            new(NotStarted, MaterialPage("styles/color/roles")),
            new(NotStarted, Hig("color"))),
        new("BitIcon", "utilities",
            new(NotStarted, Fluent("icon")),
            new(NotStarted, MaterialPage("styles/icons/overview")),
            new(NotStarted, Hig("icons"))),
        new("BitSeparator", "utilities",
            new(Complete, Fluent("divider"), Storybook("components-divider")),
            new(Complete, Material("divider")),
            new(NotStarted, Hig("layout"))),
        new("BitPullToRefresh", "utilities",
            new(NotStarted, FluentPage("wait-ux/")),
            new(NotStarted, Material("loading-indicator")),
            new(NotStarted, Hig("progress-indicators"))),

        new("BitAccordionList", "extras",
            new(NotStarted, Fluent("accordion"), Storybook("components-accordion")),
            new(NotStarted, Material("lists")),
            new(NotStarted, Hig("disclosure-controls"))),
        new("BitDataGrid", "extras",
            new(NotStarted, Storybook("components-datagrid")),
            new(NotStarted, Material("lists")),
            new(NotStarted, Hig("lists-and-tables"))),
        new("BitChart", "extras",
            new(NotStarted, FluentPage("color/")),
            new(NotStarted, MaterialPage("styles/color/roles")),
            new(NotStarted, Hig("charts"))),
        new("BitMarkdownEditor", "extras",
            new(NotStarted, Fluent("textarea"), Storybook("components-textarea")),
            new(NotStarted, Material("text-fields")),
            new(NotStarted, Hig("text-views"))),
        new("BitRichTextEditor", "extras",
            new(NotStarted, Fluent("toolbar"), Storybook("components-toolbar")),
            new(NotStarted, Material("toolbars")),
            new(NotStarted, Hig("text-views"))),
        new("BitNavPanel", "extras",
            new(Workaround, Fluent("nav"), Storybook("components-nav"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("navigation-rail"), Issue: MaterialApiIssue),
            new(NotStarted, Hig("sidebars"))),
        new("BitPhoneInput", "extras",
            new(NotStarted, Fluent("input"), Storybook("components-input")),
            new(NotStarted, Material("text-fields")),
            new(NotStarted, Hig("text-fields"))),
        new("BitTimeZonePicker", "extras",
            new(NotStarted, Fluent("combobox"), Storybook("components-combobox")),
            new(NotStarted, Material("menus")),
            new(NotStarted, Hig("pickers"))),
        new("BitMessageBox", "extras",
            new(NotStarted, Fluent("dialog"), Storybook("components-dialog")),
            new(NotStarted, Material("dialogs")),
            new(NotStarted, Hig("alerts"))),

        new("BitAiChat", "ai",
            new(NotStarted, Fluent("textarea"), Storybook("components-textarea")),
            new(NotStarted, Material("text-fields")),
            new(NotStarted, Hig("text-fields"))),

        new("BitAccentColorSwitcher", "theming",
            new(NotStarted, FluentPage("color/"), Storybook("components-swatchpicker")),
            new(Workaround, MaterialPage("styles/color/choosing-a-scheme"), Issue: MaterialAccentIssue),
            new(NotStarted, Hig("color")))
    ];

    private static string Fluent(string component) => $"https://fluent2.microsoft.design/components/web/react/core/{component}/usage/";

    private static string FluentPage(string path) => $"https://fluent2.microsoft.design/{path}";

    private static string Storybook(string id) => $"https://storybooks.fluentui.dev/react/?path=/docs/{id}--docs";

    private static string Material(string component) => $"https://m3.material.io/components/{component}/overview";

    private static string MaterialPage(string path) => $"https://m3.material.io/{path}";

    private static string Hig(string page) => $"https://developer.apple.com/design/human-interface-guidelines/{page}";
}
