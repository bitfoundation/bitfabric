//+:cnd:noEmit
namespace Boilerplate.Client.Core.DesignSystems.Material;

/// <summary>
/// The bit BlazorUI defaults of the Material design system: the parameters and the part classes its styles
/// (<c>_material.scss</c>) and its script (<c>material.ts</c>) need to draw a component the way Material 3 Expressive
/// draws it.
/// </summary>
public static class MaterialDesignSystem
{
    /// <summary>Material's surface and surface-container-low from the default seed's tonal spot scheme.</summary>
    public static IReadOnlyList<BitThemePreset> ThemePresets { get; } =
    [
        new() { Name = AppThemePresets.Light, BackgroundPrimary = "#F8F9FF", BackgroundSecondary = "#F2F3FA" },
        new() { Name = AppThemePresets.Dark, BackgroundPrimary = "#111418", BackgroundSecondary = "#191C20" }
    ];

    /// <summary>
    /// The text fields' look: <c>m3-field-outlined</c> or <c>m3-field-filled</c>. Outlined reads lighter on the
    /// template's forms, which sit in cards and dialogs.
    /// </summary>
    public const string FieldVariant = "m3-field-outlined";

    // The supporting text under a field, inset 16dp like its input.
    private const string Support = "m3-field-support";

    //#if (multitenant == true)
    /// <summary>The primary roles of _material-colors.scss, which holds a full scheme only for the accents the app's menu offers.</summary>
    public static Dictionary<string, string> CreateAccentVariables(BitTheme theme, string accentColor, bool isDark)
    {
        var primary = theme.Color.Primary.Main!;
        var (container, onContainer) = isDark ? ("40%,#000000", "30%,#FFFFFF") : ("20%,#FFFFFF", "45%,#000000");

        return new()
        {
            ["--md-sys-color-primary"] = primary,
            ["--md-sys-color-on-primary"] = theme.Color.Primary.Text!,
            ["--md-sys-color-primary-container"] = $"color-mix(in srgb,{primary} {container})",
            ["--md-sys-color-on-primary-container"] = $"color-mix(in srgb,{primary} {onContainer})",
            ["--md-sys-color-inverse-primary"] = $"color-mix(in srgb,{primary} {(isDark ? "70%,#000000" : "50%,#FFFFFF")})",
            ["--md-sys-color-secondary-container"] = $"color-mix(in srgb,{primary} {container})",
            ["--md-sys-color-on-secondary-container"] = $"color-mix(in srgb,{primary} {onContainer})"
        };
    }

    //#endif
    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { Item = "m3-nav-item", SelectedItemContainer = "m3-nav-selected bit-icon-filled" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "m3-button", Primary = "m3-control-text" } },
            new BitActionButtonParams { Classes = new() { Root = "m3-button m3-action-button", Content = "m3-control-text" } },
            new BitToggleButtonParams { Classes = new() { Root = "m3-button m3-toggle-button", Text = "m3-control-text" } },
            new BitButtonGroupParams { Classes = new() { Root = "m3-group", Text = "m3-control-text", ToggledButton = "m3-group-selected" } },
            new BitTextFieldParams { Classes = new() { Root = $"m3-field {FieldVariant}", InputWrapper = "m3-field-wrapper", Label = "m3-field-label", FieldGroup = "m3-field-box", ErrorMessageContainer = Support, Footer = Support } },
            new BitSearchBoxParams { FixedIcon = true, Classes = new() { InputContainer = "m3-search", Input = "m3-search-input", ErrorMessageContainer = Support, DescriptionContainer = Support } },
            new BitNumberFieldParams { Classes = new() { Root = "m3-float", LabelContainer = "m3-float-contents", Label = "m3-float-label", InputContainer = "m3-field-box", ErrorMessageContainer = Support, DescriptionContainer = Support } },
            new BitDatePickerParams
            {
                Classes = new()
                {
                    Root = "m3-float",
                    Label = "m3-float-label",
                    InputContainer = "m3-field-box m3-date-field",
                    ErrorMessageContainer = Support,
                    DescriptionContainer = Support,
                    TodayDayButton = "m3-today",
                    SelectedDayButton = "m3-day-selected",
                    MonthButton = "m3-month"
                }
            },
            new BitDateRangePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field", ErrorMessageContainer = Support, MonthButton = "m3-month" } },
            new BitCalendarParams { Classes = new() { TodayDayButton = "m3-today", SelectedDayButton = "m3-day-selected", MonthButton = "m3-month" } },
            new BitTimePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field", ErrorMessageContainer = Support, DescriptionContainer = Support } },
            new BitCircularTimePickerParams { Classes = new() { Root = "m3-float", Label = "m3-float-label", InputContainer = "m3-field-box m3-date-field" } },
            new BitTagsInputParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", InputContainer = "m3-field-box m3-tags", InvalidMessage = Support, Description = Support } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitOtpInputParams { Classes = new() { Input = "m3-otp-cell" } },
            new BitPhoneInputParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", FieldGroup = "m3-field-box", ErrorMessageContainer = Support, DescriptionContainer = Support, ResponsiveLabel = "m3-menu-inset", SearchBox = "m3-menu-inset", List = "m3-menu", Item = "m3-menu-item" } },
            new BitTimeZonePickerParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", Field = "m3-field-box", ErrorMessageContainer = Support, DescriptionContainer = Support, ResponsiveLabel = "m3-menu-inset", SearchBox = "m3-menu-inset", List = "m3-menu", Item = "m3-menu-item" } },
            new BitCountryPickerParams { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", Field = "m3-field-box", ErrorMessageContainer = Support, DescriptionContainer = Support, ResponsiveLabel = "m3-menu-inset", SearchBox = "m3-menu-inset", List = "m3-menu", Item = "m3-menu-item" } },
            new BitCheckboxParams { Classes = new() { Root = "m3-checkbox", Container = "m3-checkbox-layer", Indeterminate = "m3-checkbox-indeterminate", Box = "m3-checkbox-box", Icon = "m3-checkbox-icon" } },
            new BitChoiceGroupParams { Classes = new() { ItemContainer = "m3-radio-item", ItemChecked = "m3-radio-checked", ItemDisabled = "m3-radio-disabled", ItemRadioButton = "m3-radio" } },
            new BitCarouselParams { Classes = new() { Buttons = "m3-carousel-button", ButtonIcons = "m3-carousel-button-icon" } },
            new BitDataGridParams { Classes = new() { Root = "m3-grid", Toolbar = "m3-grid-toolbar", FilterRow = "m3-grid-filters", Row = "app-grid-row", Pager = "m3-grid-pager app-grid-pager", Empty = "app-grid-message", Loading = "app-grid-message", ReadError = "app-grid-message" } },
            new BitMenuButtonParams { Classes = new() { Text = "m3-control-text", OperatorButtonText = "m3-control-text", Callout = "m3-menu-popup", ItemButton = "m3-menu-item" } },
            new BitToggleParams { Classes = new() { Root = "m3-switch", Checked = "m3-switch-checked", Thumb = "m3-switch-thumb" } },
            new BitMessageParams { Variant = BitVariant.Text, Tinted = true, Classes = new() { Root = "m3-message" } },
            new BitSnackBarParams { Classes = new() { Container = "m3-snackbar" } },
            new BitNavBarParams { Indicator = BitNavBarIndicator.Pill, Classes = new() { ItemIconContainer = "m3-navbar-icon", ItemText = "m3-navbar-text", SelectedItem = "m3-navbar-selected bit-icon-filled" } },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { ToggleIconName = BitIconName.CollapseMenu, NavClasses = navClasses, Classes = new() { ToggleButton = "m3-nav-button", ToggleSearchButton = "m3-nav-button", CloseButton = "m3-nav-button" } },
            new BitPivotParams { Classes = new() { Header = "app-tabs", HeaderItem = "m3-tab" } },
            new BitSliderParams { Classes = new() { Root = "m3-slider", SliderBox = "m3-slider-box", Thumb = "m3-slider-thumb" } },
            new BitProgressParams { Classes = new() { Root = "m3-progress", BarContainer = "m3-progress-bars", Bar = "m3-progress-bar" } },
            new BitCardParams { Classes = new() { Root = "m3-surface-low" } },
            new BitAccordionListParams { Classes = new() { Root = "m3-accordion-list" } },
            new BitPanelParams { Classes = new() { Root = "m3-surface-low" } },
            new BitDialogParams { Classes = new() { Root = "m3-surface-high", Header = "m3-dialog-header", Title = "m3-dialog-title", Body = "m3-dialog-body", ButtonsContainer = "m3-dialog-actions" } },
            new BitModalParams { Classes = new() { Root = "m3-surface-high" } },
            // Material puts a dialog's confirming action last.
            new BitMessageBoxParams { Reversed = true, Classes = new() { Root = "m3-message-box", Footer = "m3-message-box-actions", ActionButton = new() { Root = "m3-button" }, CloseButton = new() { Root = "m3-button" } } },
            new BitMarkdownEditorParams { Classes = new() { Root = "m3-editor", Label = "m3-editor-label", TextArea = "m3-editor-input" } },
            new BitRichTextEditorParams { Classes = new() { Root = "m3-editor", Label = "m3-editor-label", Editor = "m3-editor-input" } }
        ];
    }

    //#if (signalR == true)
    public static IEnumerable<IBitComponentParams> CreateAiChatParameters() =>
    [
        new BitAiChatParams { Classes = new() { Root = "m3-ai", EmptyState = new() { Suggestion = new() { Root = "m3-suggestion" } } } },
        new BitAiEmptyStateParams { Classes = new() { Suggestion = new() { Root = "m3-suggestion" } } },
        new BitAiChatMessageParams { Classes = new() { Root = "m3-ai", FollowUpButton = new() { Root = "m3-suggestion" } } },
        new BitAiPromptInputParams { Classes = new() { Root = "m3-ai m3-prompt" } },
        new BitAiMessageActionsParams { Classes = new() { Root = "m3-ai" } },
        new BitAiCopyButtonParams { Classes = new() { Root = "m3-ai" } },
        new BitAiArtifactViewParams { Classes = new() { Root = "m3-ai" } },
        new BitAiConversationListParams { Classes = new() { Root = "m3-ai" } },
        new BitAiErrorViewParams { Classes = new() { Root = "m3-ai" } }
    ];
    //#endif

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Root = "m3-float m3-float-up", Label = "m3-float-label", Container = "m3-field-box", TextContainer = "m3-dropdown-text", ErrorMessageContainer = Support, DescriptionContainer = Support, Callout = "m3-menu", ResponsiveLabelContainer = "m3-menu-title", ItemButton = "m3-menu-item" } };
}
