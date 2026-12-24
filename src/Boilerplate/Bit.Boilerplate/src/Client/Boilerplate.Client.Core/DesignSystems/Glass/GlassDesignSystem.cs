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

    //#if (multitenant == true)
    /// <summary>
    /// The tint, worked out for any color the way the glass-tint mixin of _glass-tokens.scss does for the accents the app's
    /// menu offers: as text and icons it reads 4.5:1, and so does the white label on a prominent fill.
    /// </summary>
    public static Dictionary<string, string> CreateAccentVariables(BitTheme theme, string accentColor, bool isDark)
    {
        const string black = "#000000", white = "#FFFFFF", darkCard = "#1C1C1E";

        var fill = MixUntil(accentColor, black, color => BitThemeColorContrast.GetContrastRatio(white, color) >= 4.5);

        if (isDark)
        {
            // Too dark a fill would sink into the card.
            fill = MixUntil(fill, white, color => BitThemeColorContrast.GetContrastRatio(color, darkCard) >= 3);
        }

        var (toward, nearestSurface, page) = isDark ? (white, "#4B4B4F", darkCard) : (black, "#CECED4", "#F2F2F7");
        var tint = MixUntil(isDark ? theme.Color.Primary.Main! : accentColor, toward, color => BitThemeColorContrast.GetContrastRatio(color, nearestSurface) >= 4.5);
        var tintedSurface = Mix(tint, page, 34);

        return new()
        {
            ["--glass-tint"] = tint,
            ["--glass-tint-on-tint"] = MixUntil(tint, toward, color => BitThemeColorContrast.GetContrastRatio(color, tintedSurface) >= 4.5),
            ["--glass-tint-fill"] = fill
        };
    }

    private static string MixUntil(string color, string toward, Func<string, bool> isEnough)
        => Enumerable.Range(0, 101).Select(percent => Mix(toward, color, percent)).FirstOrDefault(isEnough, toward);

    /// <summary><paramref name="percent"/> of the first color in the second one, as Sass's color.mix.</summary>
    private static string Mix(string color, string other, int percent)
    {
        byte[] a = Convert.FromHexString(color.AsSpan(1)), b = Convert.FromHexString(other.AsSpan(1));

        return $"#{Convert.ToHexString([.. a.Zip(b, (x, y) => (byte)Math.Round((x * percent + y * (100 - percent)) / 100d))])}";
    }

    //#endif
    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { Item = "glass-sidebar-item", SelectedItemContainer = "glass-sidebar-selected bit-icon-filled" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "glass-button", Primary = "glass-control-text", Spinner = "glass-activity glass-activity-fit" } },
            new BitActionButtonParams { Classes = new() { Root = "glass-plain-button", Content = "glass-control-text" } },
            new BitToggleButtonParams { Classes = new() { Root = "glass-button", Text = "glass-control-text" } },
            new BitButtonGroupParams { Classes = new() { Root = "glass-group", Text = "glass-control-text", ToggledButton = "glass-group-selected" } },
            new BitTextFieldParams { Classes = new() { FieldGroup = "glass-field" } },
            new BitSearchBoxParams { FixedIcon = true, Classes = new() { InputContainer = "glass-search", Input = "glass-search-input", ErrorMessageContainer = "glass-field-message", DescriptionContainer = "glass-field-message", Callout = "glass-md glass-menu", SuggestItemButton = "glass-menu-item" } },
            new BitNumberFieldParams
            {
                IncrementIconName = BitIconName.Add,
                DecrementIconName = BitIconName.Remove,
                Classes = new() { LabelContainer = "glass-field-label", InputContainer = "glass-field", DecrementButton = "glass-stepper-minus", IncrementButton = "glass-stepper-plus" }
            },
            new BitPhoneInputParams { Classes = new() { FieldGroup = "glass-field", Callout = "glass-md glass-menu", ResponsiveLabel = "glass-list-inset", SearchBox = "glass-list-inset", List = "glass-list", Item = "glass-menu-item" } },
            new BitTimeZonePickerParams { Classes = new() { Field = "glass-field", Callout = "glass-md glass-menu", ResponsiveLabel = "glass-list-inset", SearchBox = "glass-list-inset", List = "glass-list", Item = "glass-menu-item" } },
            new BitCountryPickerParams { Classes = new() { Field = "glass-field", Callout = "glass-md glass-menu", ResponsiveLabel = "glass-list-inset", SearchBox = "glass-list-inset", List = "glass-list", Item = "glass-menu-item" } },
            new BitCheckboxParams { Classes = new() { Root = "glass-checkbox", Checked = "glass-checkbox-on", Indeterminate = "glass-checkbox-mixed", Box = "glass-checkbox-box", Icon = "glass-checkbox-icon" } },
            new BitChoiceGroupParams { Classes = new() { ItemChecked = "glass-radio-checked", ItemDisabled = "glass-radio-disabled", ItemRadioButton = "glass-radio" } },
            new BitFileUploadParams { Classes = new() { FileList = "glass-grouped", FileItem = "glass-grouped-row", FileSize = "glass-detail", StatusMessage = "glass-detail" } },
            new BitBasicListParams { Classes = new() { LoadingContent = "glass-spinner-host" } },
            new BitCarouselParams { Classes = new() { Buttons = "glass-carousel-button", ButtonIcons = "glass-sm glass-carousel-arrow" } },
            new BitDatePickerParams { Classes = new() { InputContainer = "glass-field", ClearButton = "glass-field-clear", Callout = "glass-md glass-popover", SelectedDayButton = "glass-day-selected", MonthButton = "glass-month" } },
            new BitDateRangePickerParams { Classes = new() { InputContainer = "glass-field", ClearButton = "glass-field-clear", ErrorMessageContainer = "glass-field-message", Callout = "glass-md glass-popover", MonthButton = "glass-month" } },
            new BitCalendarParams { Classes = new() { SelectedDayButton = "glass-day-selected", MonthButton = "glass-month" } },
            new BitTimePickerParams { Classes = new() { InputContainer = "glass-field", InputClearButton = "glass-field-clear", Callout = "glass-md glass-popover" } },
            new BitCircularTimePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-popover" } },
            new BitTagsInputParams { Classes = new() { InputContainer = "glass-field" } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitMenuButtonParams { Classes = new() { Text = "glass-control-text glass-menu-button-text", OperatorButtonText = "glass-control-text glass-menu-button-text", Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } },
            new BitCalloutParams { Classes = new() { Content = "glass-md glass-popover" } },
            new BitDropMenuParams { Classes = new() { Callout = "glass-md glass-menu" } },
            new BitToggleParams { Classes = new() { Root = "glass-switch", Checked = "glass-switch-on", Thumb = "glass-switch-knob" } },
            new BitSliderParams { Classes = new() { Root = "glass-slider", Thumb = "glass-slider-knob" } },
            new BitPivotParams { Classes = new() { Header = "glass-segmented app-tabs", HeaderItem = "glass-segment" } },
            new BitNavBarParams { Indicator = BitNavBarIndicator.None, Classes = new() { Root = "glass-sm glass-tab-bar", ItemWrapper = "glass-tab-wrapper", Item = "glass-tab", SelectedItem = "glass-tab-selected bit-icon-filled" } },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { NavClasses = navClasses, Classes = new() { Root = "glass-sidebar" }, SearchBoxClasses = new() { InputContainer = "glass-sidebar-search" } },
            new BitDialogParams { Classes = new() { Container = "glass-lg glass-alert", Header = "glass-alert-header", ButtonsContainer = "glass-alert-buttons" } },
            new BitPanelParams { Classes = new() { Container = "glass-lg glass-sheet glass-panel" } },
            new BitModalParams { Classes = new() { Content = "glass-lg glass-sheet" } },
            new BitSnackBarParams { Variant = BitVariant.Text, ShowIcon = true, Classes = new() { Container = "glass-md glass-snackbar", Title = "glass-snackbar-text", Body = "glass-snackbar-text", DismissButton = "glass-snackbar-text" } },
            new BitScrollToTopParams { Classes = new() { Root = "glass-sm glass-round-button" } },
            new BitTagParams { Classes = new() { Root = "glass-tag" } },
            new BitStepperParams { Classes = new() { Text = "glass-step-text", CompactText = "glass-step-text" } },
            new BitMessageParams { Variant = BitVariant.Text, Tinted = true },
            new BitAccordionParams { Classes = new() { Root = "glass-disclosure-group", Expanded = "glass-disclosure-open", ExpanderIconWrapper = "glass-disclosure", ExpanderIcon = "glass-disclosure-icon" } },
            new BitAccordionListParams
            {
                Joined = true,
                Classes = new() { Root = "glass-disclosure-group", ItemExpanded = "glass-disclosure-open", ItemExpanderIconWrapper = "glass-disclosure", ItemExpanderIcon = "glass-disclosure-icon" }
            },
            new BitMessageBoxParams { Reversed = true, Classes = new() { Root = "glass-alert-box", Footer = "glass-alert-buttons" } },
            new BitDataGridParams
            {
                Striped = false,
                RowHeight = 44,
                Classes = new() { Toolbar = "glass-grid-toolbar", FilterRow = "glass-grid-filters", Row = "app-grid-row", Pager = "glass-grid-pager app-grid-pager", Empty = "app-grid-message", Loading = "glass-spinner-host app-grid-message", ReadError = "app-grid-message" }
            },
            new BitChartParams { Classes = new() { Loading = "glass-spinner-host" } },
            new BitMarkdownEditorParams { Classes = new() { Root = "glass-editor", Label = "glass-editor-label", TextArea = "glass-editor-input" } },
            new BitRichTextEditorParams
            {
                Classes = new() { Root = "glass-editor", Label = "glass-editor-label", Toolbar = "glass-editor-toolbar", Button = "glass-editor-button", Panel = "glass-editor-panel", Editor = "glass-editor-input" }
            },
            new BitLoadingParams { Classes = new() { Root = "glass-loader", Container = "glass-activity", Child = "glass-activity-child" } },
            new BitPullToRefreshParams
            {
                Classes = new() { SpinnerWrapper = "glass-sm", Spinner = "glass-activity glass-activity-held", SpinnerRefreshing = "glass-activity-running", SpinnerComplete = "glass-activity-done" }
            }
        ];
    }

    //#if (signalR == true)
    public static IEnumerable<IBitComponentParams> CreateAiChatParameters() =>
    [
        new BitAiChatParams { Classes = new() { EmptyState = new() { Suggestion = new() { Root = "glass-suggestion" } } } },
        new BitAiEmptyStateParams { Classes = new() { Suggestion = new() { Root = "glass-suggestion" } } },
        new BitAiChatMessageParams { Classes = new() { FollowUpButton = new() { Root = "glass-suggestion" } } },
        new BitAiPromptInputParams { Classes = new() { Menu = "glass-md glass-menu", MenuItem = "glass-menu-item" } },
        new BitAiToolApprovalParams { Classes = new() { Actions = "glass-own-colors" } }
    ];
    //#endif

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Label = "glass-field-label", Container = "glass-field", Callout = "glass-md glass-menu glass-list", ResponsiveLabelContainer = "glass-list-title", ItemButton = "glass-menu-item" } };
}
