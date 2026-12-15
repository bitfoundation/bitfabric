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

    private const string MaterialLoadingIndicatorIssue = "https://github.com/bitfoundation/bitplatform/issues/15829";

    private const string MaterialTabIndicatorIssue = "https://github.com/bitfoundation/bitplatform/issues/15830";

    private const string MaterialApiIssue = "https://github.com/bitfoundation/bitplatform/issues/15831";

    private const string GlassAccentIssue = "https://github.com/bitfoundation/bitplatform/issues/15825";

    private const string GlassApiIssue = "https://github.com/bitfoundation/bitplatform/issues/15833";

    private static IReadOnlyList<DesignSystemComponent>? components;

    /// <summary>The design systems with a layer of the template's own; Basic, bit BlazorUI's preset alone, has nothing here to complete.</summary>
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
            new(Workaround, Fluent("button"), Storybook("components-button-button"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("buttons"), Issue: MaterialTonalIssue),
            new(Complete, Hig("buttons"))),
        new("BitActionButton", "buttons",
            new(Workaround, Fluent("button"), Storybook("components-button-button"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("buttons"), Issue: MaterialApiIssue),
            new(Workaround, Hig("buttons"), Issue: GlassApiIssue)),
        new("BitToggleButton", "buttons",
            new(Workaround, Fluent("button"), Storybook("components-button-togglebutton"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("buttons"), Issue: MaterialApiIssue),
            new(Complete, Hig("toggles"))),

        new("BitTextField", "inputs",
            new(Workaround, Fluent("input"), Storybook("components-input"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("text-fields"), Issue: MaterialFloatingLabelIssue),
            new(Complete, Hig("text-fields"))),
        new("BitSearchBox", "inputs",
            new(Complete, Fluent("searchbox"), Storybook("components-searchbox")),
            new(Complete, Material("search")),
            new(Workaround, Hig("search-fields"), Issue: GlassApiIssue)),
        new("BitNumberField", "inputs",
            new(Complete, Fluent("spin"), Storybook("components-spinbutton")),
            new(Workaround, Material("text-fields"), Issue: MaterialFloatingLabelIssue),
            new(Complete, Hig("steppers"))),
        new("BitOtpInput", "inputs",
            new(Complete, Fluent("input"), Storybook("components-input")),
            new(Complete, Material("text-fields")),
            new(Complete, Hig("digit-entry-views"))),
        new("BitDropdown", "inputs",
            new(Workaround, Fluent("dropdown"), Storybook("components-dropdown"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("menus"), Issue: MaterialFloatingLabelIssue),
            new(Workaround, Hig("pop-up-buttons"), Issue: GlassApiIssue)),
        new("BitCheckbox", "inputs",
            new(Workaround, Fluent("checkbox"), Storybook("components-checkbox"), Issue: Fluent2ApiIssue),
            new(Complete, Material("checkbox")),
            new(Complete, Hig("toggles"))),
        new("BitChoiceGroup", "inputs",
            new(Workaround, Fluent("radiogroup"), Storybook("components-radiogroup"), Issue: Fluent2ApiIssue),
            new(Complete, Material("radio-button")),
            new(Complete, Hig("toggles"))),
        new("BitToggle", "inputs",
            new(Complete, Fluent("switch"), Storybook("components-switch")),
            new(Workaround, Material("switch"), Issue: MaterialApiIssue),
            new(Workaround, Hig("toggles"), Issue: GlassApiIssue)),
        new("BitFileUpload", "inputs",
            new(Complete, Fluent("button"), Storybook("components-button-button")),
            new(Complete, Material("buttons")),
            new(Complete, Hig("file-management"))),

        new("BitDatePicker", "pickers",
            new(Complete, Storybook("compat-components-datepicker")),
            new(Workaround, Material("date-pickers"), Issue: MaterialFloatingLabelIssue),
            new(Workaround, Hig("pickers"), Issue: GlassApiIssue)),
        new("BitColorPicker", "pickers",
            new(Complete, Storybook("components-colorpicker")),
            new(Complete, MaterialPage("styles/color/roles")),
            new(Complete, Hig("color-wells"))),

        new("BitBasicList", "lists",
            new(Complete, Fluent("list"), Storybook("components-list")),
            new(Complete, Material("lists")),
            new(Workaround, Hig("lists-and-tables"), Issue: GlassApiIssue)),
        new("BitCarousel", "lists",
            new(Complete, Fluent("carousel"), Storybook("components-carousel-carousel")),
            new(Complete, Material("carousel")),
            new(Workaround, Hig("page-controls"), Issue: GlassApiIssue)),

        new("BitPivot", "navs",
            new(Workaround, Fluent("tablist"), Storybook("components-tablist"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("tabs"), Issue: MaterialTabIndicatorIssue),
            new(Workaround, Hig("segmented-controls"), Issue: GlassApiIssue)),
        new("BitNavBar", "navs",
            new(Workaround, Fluent("tablist"), Storybook("components-tablist"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("navigation-bar"), Issue: MaterialApiIssue),
            new(Workaround, Hig("tab-bars"), Issue: GlassApiIssue)),
        new("BitDropMenu", "navs",
            new(Complete, Fluent("menu"), Storybook("components-menu-menu")),
            new(Complete, Material("menus")),
            new(Workaround, Hig("pull-down-buttons"), Issue: GlassApiIssue)),

        new("BitMessage", "notifications",
            new(Workaround, Fluent("messagebar"), Storybook("components-messagebar"), Issue: Fluent2ApiIssue),
            new(Complete, MaterialPage("styles/color/roles")),
            new(Complete, Hig("feedback"))),
        new("BitTag", "notifications",
            new(Workaround, Fluent("tag"), Storybook("components-tag-tag"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("chips"), Issue: MaterialApiIssue),
            new(Complete, Hig("token-fields"))),
        new("BitPersona", "notifications",
            new(Workaround, Fluent("persona"), Storybook("components-persona"), Issue: Fluent2ApiIssue),
            new(Complete, Material("lists")),
            new(Complete, Hig("lists-and-tables"))),
        new("BitEmptyState", "notifications",
            new(Complete, FluentPage("content-design/")),
            new(Complete, MaterialPage("foundations/content-design/overview")),
            new(Complete, Hig("writing"))),
        new("BitSnackBar", "notifications",
            new(Workaround, Fluent("toast"), Storybook("components-toast"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("snackbar"), Issue: MaterialApiIssue),
            new(Workaround, Hig("feedback"), Issue: GlassApiIssue)),

        new("BitProgress", "progress",
            new(Complete, Fluent("progressbar"), Storybook("components-progressbar")),
            new(Workaround, Material("progress-indicators"), Issue: MaterialProgressIssue),
            new(Complete, Hig("progress-indicators"))),
        new("BitShimmer", "progress",
            new(Complete, Fluent("skeleton"), Storybook("components-skeleton")),
            new(Complete, Material("loading-indicator")),
            new(Complete, Hig("loading"))),
        new("BitEllipsisLoading", "progress",
            new(Complete, Fluent("spinner"), Storybook("components-spinner")),
            new(Workaround, Material("loading-indicator"), Issue: MaterialLoadingIndicatorIssue),
            new(Complete, Hig("progress-indicators"))),
        new("BitRingLoading", "progress",
            new(Complete, Fluent("spinner"), Storybook("components-spinner")),
            new(Workaround, Material("loading-indicator"), Issue: MaterialLoadingIndicatorIssue),
            new(Complete, Hig("progress-indicators"))),
        new("BitRippleLoading", "progress",
            new(Complete, Fluent("spinner"), Storybook("components-spinner")),
            new(Workaround, Material("loading-indicator"), Issue: MaterialLoadingIndicatorIssue),
            new(Complete, Hig("progress-indicators"))),
        new("BitRollingSquareLoading", "progress",
            new(Complete, Fluent("spinner"), Storybook("components-spinner")),
            new(Workaround, Material("loading-indicator"), Issue: MaterialLoadingIndicatorIssue),
            new(Complete, Hig("progress-indicators"))),

        new("BitCard", "surfaces",
            new(Workaround, Fluent("card"), Storybook("components-card-card"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("cards"), Issue: MaterialApiIssue),
            new(Complete, Hig("boxes"))),
        new("BitAccordion", "surfaces",
            new(Complete, Fluent("accordion"), Storybook("components-accordion")),
            new(Complete, Material("lists")),
            new(Complete, Hig("disclosure-controls"))),
        new("BitDialog", "surfaces",
            new(Complete, Fluent("dialog"), Storybook("components-dialog")),
            new(Complete, Material("dialogs")),
            new(Workaround, Hig("alerts"), Issue: GlassApiIssue)),
        new("BitModal", "surfaces",
            new(Workaround, Fluent("dialog"), Storybook("components-dialog"), Issue: Fluent2ApiIssue),
            new(Complete, Material("dialogs")),
            new(Workaround, Hig("sheets"), Issue: GlassApiIssue)),
        new("BitPanel", "surfaces",
            new(Workaround, Fluent("drawer"), Storybook("components-drawer"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("side-sheets"), Issue: MaterialApiIssue),
            new(Workaround, Hig("sheets"), Issue: GlassApiIssue)),

        new("BitText", "utilities",
            new(Complete, Fluent("text"), Storybook("components-text")),
            new(Workaround, MaterialPage("styles/typography/overview"), Issue: MaterialApiIssue),
            new(Complete, Hig("typography"))),
        new("BitLabel", "utilities",
            new(Complete, Fluent("label"), Storybook("components-label")),
            new(Complete, MaterialPage("styles/typography/applying-type")),
            new(Complete, Hig("labels"))),
        new("BitLink", "utilities",
            new(Workaround, Fluent("link"), Storybook("components-link"), Issue: Fluent2ApiIssue),
            new(Complete, MaterialPage("styles/color/roles")),
            new(Complete, Hig("color"))),
        new("BitIcon", "utilities",
            new(Partial, Fluent("icon")),
            new(NotStarted, MaterialPage("styles/icons/overview")),
            new(NotStarted, Hig("icons"))),
        new("BitSeparator", "utilities",
            new(Complete, Fluent("divider"), Storybook("components-divider")),
            new(Complete, Material("divider")),
            new(Complete, Hig("layout"))),
        new("BitPullToRefresh", "utilities",
            new(Complete, FluentPage("wait-ux/")),
            new(Complete, Material("loading-indicator")),
            new(Workaround, Hig("progress-indicators"), Issue: GlassApiIssue)),

        new("BitAccordionList", "extras",
            new(Complete, Fluent("accordion"), Storybook("components-accordion")),
            new(Complete, Material("lists")),
            new(Workaround, Hig("disclosure-controls"), Issue: GlassApiIssue)),
        new("BitDataGrid", "extras",
            new(Workaround, Storybook("components-datagrid"), Issue: Fluent2ApiIssue),
            new(Complete, Material("lists")),
            new(Workaround, Hig("lists-and-tables"), Issue: GlassApiIssue)),
        new("BitChart", "extras",
            new(Complete, FluentPage("color/")),
            new(Complete, MaterialPage("styles/color/roles")),
            new(Workaround, Hig("charts"), Issue: GlassApiIssue)),
        new("BitMarkdownEditor", "extras",
            new(Complete, Fluent("textarea"), Storybook("components-textarea")),
            new(Complete, Material("text-fields")),
            new(Complete, Hig("text-views"))),
        new("BitRichTextEditor", "extras",
            new(Complete, Fluent("toolbar"), Storybook("components-toolbar")),
            new(Complete, Material("toolbars")),
            new(Complete, Hig("text-views"))),
        new("BitNavPanel", "extras",
            new(Workaround, Fluent("nav"), Storybook("components-nav"), Issue: Fluent2ApiIssue),
            new(Workaround, Material("navigation-rail"), Issue: MaterialApiIssue),
            new(Workaround, Hig("sidebars"), Issue: GlassApiIssue)),
        new("BitPhoneInput", "extras",
            new(Complete, Fluent("input"), Storybook("components-input")),
            new(Workaround, Material("text-fields"), Issue: MaterialFloatingLabelIssue),
            new(Workaround, Hig("text-fields"), Issue: GlassApiIssue)),
        new("BitTimeZonePicker", "extras",
            new(Complete, Fluent("combobox"), Storybook("components-combobox")),
            new(Workaround, Material("menus"), Issue: MaterialFloatingLabelIssue),
            new(Workaround, Hig("pickers"), Issue: GlassApiIssue)),
        new("BitMessageBox", "extras",
            new(Complete, Fluent("dialog"), Storybook("components-dialog")),
            new(Complete, Material("dialogs")),
            new(Complete, Hig("alerts"))),

        new("BitAiChat", "ai",
            new(Complete, Fluent("textarea"), Storybook("components-textarea")),
            new(Complete, Material("text-fields")),
            new(Workaround, Hig("text-fields"), Issue: GlassApiIssue)),

        new("BitAccentColorSwitcher", "theming",
            new(Complete, FluentPage("color/"), Storybook("components-swatchpicker")),
            new(Workaround, MaterialPage("styles/color/choosing-a-scheme"), Issue: MaterialAccentIssue),
            new(Workaround, Hig("color"), Issue: GlassAccentIssue))
    ];

    private static string Fluent(string component) => $"https://fluent2.microsoft.design/components/web/react/core/{component}/usage/";

    private static string FluentPage(string path) => $"https://fluent2.microsoft.design/{path}";

    private static string Storybook(string id) => $"https://storybooks.fluentui.dev/react/?path=/docs/{id}--docs";

    private static string Material(string component) => $"https://m3.material.io/components/{component}/overview";

    private static string MaterialPage(string path) => $"https://m3.material.io/{path}";

    private static string Hig(string page) => $"https://developer.apple.com/design/human-interface-guidelines/{page}";
}
