//+:cnd:noEmit
namespace Boilerplate.Client.Core.DesignSystems.Fluent2;

/// <summary>
/// The bit BlazorUI defaults of the Fluent 2 design system: the parameters and the part classes its styles
/// (<c>_fluent2.scss</c>) need to draw a component the way Fluent UI React v9 draws it.
/// </summary>
public static class Fluent2DesignSystem
{
    /// <summary>Fluent 2's own page and card surfaces, colorNeutralBackground1 and colorNeutralBackground2.</summary>
    public static IReadOnlyList<BitThemePreset> ThemePresets { get; } =
    [
        new() { Name = AppThemePresets.Light, BackgroundPrimary = "#FFFFFF", BackgroundSecondary = "#FAFAFA" },
        new() { Name = AppThemePresets.Dark, BackgroundPrimary = "#292929", BackgroundSecondary = "#1F1F1F" }
    ];

    //#if (multitenant == true)
    /// <summary>The tokens of Fluent's blue brand ramp that its styles read past the primary color, in shades of a tenant's color.</summary>
    public static Dictionary<string, string> CreateAccentVariables(BitTheme theme, string accentColor, bool isDark) => new()
    {
        ["--colorBrandBackground"] = "var(--bit-clr-pri)",
        ["--colorBrandBackground2"] = "color-mix(in srgb, var(--bit-clr-pri) 10%, transparent)",
        ["--colorBrandBackgroundInvertedSelected"] = "color-mix(in srgb, var(--bit-clr-pri) 20%, #FFFFFF)",
        ["--colorBrandForeground1"] = "color-mix(in srgb, var(--bit-clr-pri) 55%, var(--bit-clr-fg-pri))",
        ["--colorBrandStroke2Contrast"] = isDark ? "color-mix(in srgb, var(--bit-clr-pri) 40%, #000000)" : "color-mix(in srgb, var(--bit-clr-pri) 30%, #FFFFFF)"
    };

    //#endif
    // The message under a field, for the components without a variable for its size.
    private const string Message = "fluent2-field-message";

    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { SelectedItemContainer = "fluent2-nav-selected bit-icon-filled", SelectedItem = "fluent2-nav-selected-text" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "fluent2-button", Primary = "fluent2-control-text" } },
            new BitActionButtonParams { Classes = new() { Root = "fluent2-subtle-button", Content = "fluent2-control-text" } },
            new BitToggleButtonParams { Classes = new() { Root = "fluent2-button", Text = "fluent2-control-text" } },
            new BitButtonGroupParams { Classes = new() { Root = "fluent2-group", Text = "fluent2-control-text", ToggledButton = "fluent2-group-selected" } },
            new BitTextFieldParams { Classes = new() { FieldGroup = "fluent2-field" } },
            new BitSearchBoxParams { FixedIcon = true, Classes = new() { InputContainer = "fluent2-field", ErrorMessageContainer = Message, DescriptionContainer = Message } },
            new BitNumberFieldParams { Classes = new() { LabelContainer = "fluent2-field-label", InputContainer = "fluent2-field" } },
            new BitDatePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", ClearButton = "fluent2-date-clear", MonthButton = "fluent2-month" } },
            new BitDateRangePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", ClearButton = "fluent2-date-clear", ErrorMessageContainer = Message, MonthButton = "fluent2-month" } },
            new BitCalendarParams { Classes = new() { MonthButton = "fluent2-month" } },
            new BitTimePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", InputClearButton = "fluent2-date-clear" } },
            new BitCircularTimePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon" } },
            new BitTagsInputParams { Classes = new() { InputContainer = "fluent2-field" } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitMenuButtonParams { Classes = new() { Text = "fluent2-control-text", OperatorButtonText = "fluent2-control-text", Callout = "fluent2-menu-popup", ItemButton = "fluent2-list-item" } },
            new BitCheckboxParams { Classes = new() { Box = "fluent2-checkbox-box" } },
            new BitToggleParams { Classes = new() { Button = "fluent2-toggle-track" } },
            new BitSliderParams { Classes = new() { Root = "fluent2-slider" } },
            new BitTagParams { Classes = new() { Selected = "fluent2-tag-selected" } },
            new BitDataGridParams { Classes = new() { Root = "fluent2-grid", Row = "app-grid-row", Pager = "app-grid-pager", Empty = "app-grid-message", Loading = "app-grid-message", ReadError = "app-grid-message" } },
            new BitMessageParams
            {
                Variant = BitVariant.Outline,
                Tinted = true,
                Classes = new()
                {
                    Root = "fluent2-message",
                    ContentContainer = "fluent2-status-text",
                    ExpanderButton = "fluent2-status-dismiss",
                    DismissButton = "fluent2-status-dismiss"
                }
            },
            new BitSnackBarParams
            {
                Variant = BitVariant.Text,
                ShowIcon = true,
                Classes = new() { Title = "fluent2-status-text", Body = "fluent2-status-text", DismissButton = "fluent2-status-dismiss" }
            },
            new BitShimmerParams { Classes = new() { ShimmerWrapper = "fluent2-stencil" } },
            new BitDialogParams
            {
                Classes = new()
                {
                    Header = "fluent2-dialog-header",
                    Title = "fluent2-dialog-title",
                    Message = "fluent2-dialog-message",
                    ButtonsContainer = "fluent2-dialog-actions",
                    OkButton = "fluent2-button",
                    CancelButton = "fluent2-button fluent2-dialog-cancel"
                }
            },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { NavClasses = navClasses },
            new BitPivotParams { Classes = new() { Header = "app-tabs", HeaderItem = "fluent2-tab" } },
            new BitOtpInputParams { Classes = new() { Input = "fluent2-input" } },
            new BitColorPickerParams
            {
                Classes = new()
                {
                    SaturationPicker = "fluent2-color-area",
                    SaturationThumb = "fluent2-color-thumb",
                    HueSlider = "fluent2-color-track",
                    AlphaSlider = "fluent2-color-track",
                    SliderInput = "fluent2-color-slider-input",
                    FieldInput = "fluent2-input",
                    Preset = "fluent2-swatch",
                    SelectedPreset = "fluent2-swatch-selected"
                }
            },
            new BitCarouselParams { Classes = new() { Buttons = "fluent2-carousel-button", ButtonIcons = "fluent2-carousel-button-icon" } },
            new BitPhoneInputParams { Classes = new() { FieldGroup = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } },
            new BitTimeZonePickerParams { Classes = new() { Field = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } },
            new BitCountryPickerParams { Classes = new() { Field = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } },
            new BitMarkdownEditorParams { Classes = new() { Root = "fluent2-field", TextArea = "fluent2-editor-input" } },
            new BitRichTextEditorParams { Classes = new() { Root = "fluent2-field", Editor = "fluent2-editor-input" } },
            new BitAccentColorSwitcherParams { Classes = new() { Swatch = "fluent2-swatch", ActiveSwatch = "fluent2-swatch-selected" } },
            new BitNavBarParams
            {
                Indicator = BitNavBarIndicator.Line,
                Classes = new() { Item = "fluent2-navbar-item", SelectedItem = "fluent2-navbar-selected bit-icon-filled" }
            }
        ];
    }

    //#if (signalR == true)
    public static IEnumerable<IBitComponentParams> CreateAiChatParameters() =>
    [
        new BitAiPromptInputParams { Classes = new() { Root = "fluent2-field" } },
        new BitAiChatParams { Classes = new() { EmptyState = new() { Suggestions = "fluent2-own-colors" }, ScrollToLatest = new() { Root = "fluent2-own-colors" } } },
        new BitAiEmptyStateParams { Classes = new() { Suggestions = "fluent2-own-colors" } },
        new BitAiChatMessageParams { Classes = new() { FollowUps = "fluent2-own-colors" } },
        new BitAiScrollToLatestParams { Classes = new() { Root = "fluent2-own-colors" } },
        new BitAiToolApprovalParams { Classes = new() { Actions = "fluent2-own-colors" } },
        new BitAiThinkingIndicatorParams { Classes = new() { Root = "fluent2-inline-loading" } },
        new BitAiAgentStepViewParams { Classes = new() { Root = "fluent2-inline-loading" } },
        new BitAiToolCallViewParams { Classes = new() { Root = "fluent2-inline-loading" } },
        new BitAiReasoningPartViewParams { Classes = new() { Root = "fluent2-inline-loading" } }
    ];
    //#endif

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Label = "fluent2-field-label", Container = "fluent2-field", Callout = "fluent2-list", ResponsiveLabelContainer = "fluent2-list-title", ItemButton = "fluent2-list-item" } };
}
