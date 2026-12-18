//+:cnd:noEmit
namespace Boilerplate.Client.Core.DesignSystems.Glass;

/// <summary>
/// The bit BlazorUI defaults of the Glass design system: the parameters and the part classes its styles
/// (<c>_glass.scss</c>) and its script (<c>glass.ts</c>) need to draw a component the way iOS 27's Liquid Glass draws it.
/// Glass goes only on what floats over the content (<c>glass-sm</c>, <c>glass-md</c>, <c>glass-lg</c>); pages, cards and
/// lists stay solid.
/// </summary>
public static class GlassDesignSystem
{
    /// <summary>The grouped background and the secondary grouped background of iOS, the page and its cards.</summary>
    public static IReadOnlyList<BitThemePreset> ThemePresets { get; } =
    [
        new() { Name = AppThemePresets.Light, BackgroundPrimary = "#F2F2F7", BackgroundSecondary = "#FFFFFF" },
        new() { Name = AppThemePresets.Dark, BackgroundPrimary = "#000000", BackgroundSecondary = "#1C1C1E" }
    ];

    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { Item = "glass-sidebar-item", SelectedItemContainer = "glass-sidebar-selected bit-icon-filled" };

        return
        [
            new BitLazyParams<BitButtonParams>(() => new BitButtonParams { Classes = new() { Root = "glass-button", Spinner = "glass-activity glass-activity-fit" } }),
            new BitLazyParams<BitActionButtonParams>(() => new BitActionButtonParams { Classes = new() { Root = "glass-plain-button" } }),
            new BitLazyParams<BitToggleButtonParams>(() => new BitToggleButtonParams { Classes = new() { Root = "glass-button" } }),
            new BitLazyParams<BitTextFieldParams>(() => new BitTextFieldParams { Classes = new() { FieldGroup = "glass-field" } }),
            new BitLazyParams<BitSearchBoxParams>(() => new BitSearchBoxParams { FixedIcon = true, Classes = new() { InputContainer = "glass-search", Input = "glass-search-input", Callout = "glass-md glass-menu", SuggestItemButton = "glass-menu-item" } }),
            new BitLazyParams<BitNumberFieldParams>(() => new BitNumberFieldParams
            {
                IncrementIconName = BitIconName.Add,
                DecrementIconName = BitIconName.Remove,
                Classes = new() { InputContainer = "glass-field", DecrementButton = "glass-stepper-minus", IncrementButton = "glass-stepper-plus" }
            }),
            new BitLazyParams<BitPhoneInputParams>(() => new BitPhoneInputParams { Classes = new() { FieldGroup = "glass-field", Callout = "glass-md glass-menu", Item = "glass-menu-item" } }),
            new BitLazyParams<BitTimeZonePickerParams>(() => new BitTimeZonePickerParams { Classes = new() { Field = "glass-field", Callout = "glass-md glass-menu", Item = "glass-menu-item" } }),
            new BitLazyParams<BitCheckboxParams>(() => new BitCheckboxParams { Classes = new() { Root = "glass-checkbox", Checked = "glass-checkbox-on", Indeterminate = "glass-checkbox-mixed", Box = "glass-checkbox-box", Icon = "glass-checkbox-icon" } }),
            new BitLazyParams<BitChoiceGroupParams>(() => new BitChoiceGroupParams { Classes = new() { ItemChecked = "glass-radio-checked", ItemDisabled = "glass-radio-disabled", ItemRadioButton = "glass-radio" } }),
            new BitLazyParams<BitFileUploadParams>(() => new BitFileUploadParams { Classes = new() { FileList = "glass-grouped", FileItem = "glass-grouped-row", FileSize = "glass-detail", StatusMessage = "glass-detail" } }),
            new BitLazyParams<BitBasicListParams>(() => new BitBasicListParams { Classes = new() { LoadingContent = "glass-spinner-host" } }),
            new BitLazyParams<BitCarouselParams>(() => new BitCarouselParams { Classes = new() { Buttons = "glass-carousel-button", ButtonIcons = "glass-sm glass-carousel-arrow" } }),
            new BitLazyParams<BitDatePickerParams>(() => new BitDatePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-popover" } }),
            new BitLazyParams<BitDateRangePickerParams>(() => new BitDateRangePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-popover" } }),
            new BitLazyParams<BitDropdownParams<BitDropdownItem<string>, string>>(() => DropdownParameters<BitDropdownItem<string>, string>()),
            new BitLazyParams<BitDropdownParams<BitDropdownOption<string>, string>>(() => DropdownParameters<BitDropdownOption<string>, string>()),
            new BitLazyParams<BitMenuButtonParams>(() => new BitMenuButtonParams { Classes = new() { Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } }),
            new BitLazyParams<BitDropMenuParams>(() => new BitDropMenuParams { Classes = new() { Callout = "glass-md glass-menu" } }),
            new BitLazyParams<BitToggleParams>(() => new BitToggleParams { Classes = new() { Root = "glass-switch", Checked = "glass-switch-on", Thumb = "glass-switch-knob" } }),
            new BitLazyParams<BitSliderParams>(() => new BitSliderParams { Classes = new() { Root = "glass-slider", Thumb = "glass-slider-knob" } }),
            new BitLazyParams<BitPivotParams>(() => new BitPivotParams { Classes = new() { Header = "glass-segmented", HeaderItem = "glass-segment" } }),
            new BitLazyParams<BitNavBarParams>(() => new BitNavBarParams { Indicator = BitNavBarIndicator.None, Justified = true, Classes = new() { Root = "glass-sm glass-tab-bar", ItemWrapper = "glass-tab-wrapper", Item = "glass-tab", SelectedItem = "glass-tab-selected bit-icon-filled" } }),
            new BitLazyParams<BitNavParams>(() => new BitNavParams { Classes = navClasses }),
            new BitLazyParams<BitNavPanelParams>(() => new BitNavPanelParams { NavClasses = navClasses, Classes = new() { Root = "glass-sidebar" }, SearchBoxClasses = new() { InputContainer = "glass-sidebar-search" } }),
            new BitLazyParams<BitDialogParams>(() => new BitDialogParams { Classes = new() { Container = "glass-lg glass-alert", ButtonsContainer = "glass-alert-buttons" } }),
            new BitLazyParams<BitPanelParams>(() => new BitPanelParams { Classes = new() { Container = "glass-lg glass-sheet glass-panel" } }),
            new BitLazyParams<BitModalParams>(() => new BitModalParams { Classes = new() { Content = "glass-lg glass-sheet" } }),
            new BitLazyParams<BitSnackBarParams>(() => new BitSnackBarParams { Classes = new() { Container = "glass-md glass-snackbar" } }),
            new BitLazyParams<BitScrollToTopParams>(() => new BitScrollToTopParams { Classes = new() { Root = "glass-sm" } }),
            new BitLazyParams<BitMessageParams>(() => new BitMessageParams { Variant = BitVariant.Text, Tinted = true }),
            new BitLazyParams<BitAccordionParams>(() => new BitAccordionParams { Classes = new() { Expanded = "glass-disclosure-open", ExpanderIconWrapper = "glass-disclosure", ExpanderIcon = "glass-disclosure-icon" } }),
            new BitLazyParams<BitAccordionListParams>(() => new BitAccordionListParams
            {
                Joined = true,
                Classes = new() { ItemExpanded = "glass-disclosure-open", ItemExpanderIconWrapper = "glass-disclosure", ItemExpanderIcon = "glass-disclosure-icon" }
            }),
            new BitLazyParams<BitMessageBoxParams>(() => new BitMessageBoxParams { Reversed = true, ShowCloseButton = false, Classes = new() { Root = "glass-alert-box", Footer = "glass-alert-buttons" } }),
            new BitLazyParams<BitDataGridParams>(() => new BitDataGridParams
            {
                Bordered = false,
                Striped = false,
                RowHeight = 44,
                Classes = new() { Toolbar = "glass-grid-toolbar", FilterRow = "glass-grid-filters", Pager = "glass-grid-pager", Loading = "glass-spinner-host" }
            }),
            new BitLazyParams<BitChartParams>(() => new BitChartParams { Classes = new() { Loading = "glass-spinner-host" } }),
            new BitLazyParams<BitMarkdownEditorParams>(() => new BitMarkdownEditorParams { Classes = new() { Root = "glass-editor", Label = "glass-editor-label", TextArea = "glass-editor-input" } }),
            new BitLazyParams<BitRichTextEditorParams>(() => new BitRichTextEditorParams
            {
                Classes = new() { Root = "glass-editor", Label = "glass-editor-label", Toolbar = "glass-editor-toolbar", Button = "glass-editor-button", Panel = "glass-editor-panel", Editor = "glass-editor-input" }
            }),
            new BitLazyParams<BitLoadingParams>(() => new BitLoadingParams { Classes = new() { Root = "glass-loader", Container = "glass-activity", Child = "glass-activity-child" } }),
            new BitLazyParams<BitPullToRefreshParams>(() => new BitPullToRefreshParams
            {
                Classes = new() { SpinnerWrapper = "glass-sm", Spinner = "glass-activity glass-activity-held", SpinnerRefreshing = "glass-activity-running", SpinnerComplete = "glass-activity-done" }
            })
        ];
    }

    //#if (signalR == true)
    public static IEnumerable<IBitComponentParams> CreateAiChatParameters() =>
    [
        new BitAiChatParams { Classes = new() { EmptyState = new() { Suggestion = new() { Root = "glass-suggestion" } } } },
        new BitAiEmptyStateParams { Classes = new() { Suggestion = new() { Root = "glass-suggestion" } } },
        new BitAiChatMessageParams { Classes = new() { FollowUpButton = new() { Root = "glass-suggestion" } } },
        new BitAiPromptInputParams { Classes = new() { Menu = "glass-md glass-menu", MenuItem = "glass-menu-item" } }
    ];
    //#endif

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Container = "glass-field", Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } };
}
