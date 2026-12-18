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

    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { SelectedItemContainer = "fluent2-nav-selected bit-icon-filled", SelectedItem = "fluent2-nav-selected-text" };

        return
        [
            new BitLazyParams<BitButtonParams>(() => new BitButtonParams { Classes = new() { Root = "fluent2-button", Primary = "fluent2-control-text" } }),
            new BitLazyParams<BitActionButtonParams>(() => new BitActionButtonParams { Classes = new() { Root = "fluent2-subtle-button" } }),
            new BitLazyParams<BitToggleButtonParams>(() => new BitToggleButtonParams { Classes = new() { Root = "fluent2-button", Text = "fluent2-control-text" } }),
            new BitLazyParams<BitTextFieldParams>(() => new BitTextFieldParams { Classes = new() { FieldGroup = "fluent2-field" } }),
            new BitLazyParams<BitSearchBoxParams>(() => new BitSearchBoxParams { Classes = new() { InputContainer = "fluent2-field" } }),
            new BitLazyParams<BitNumberFieldParams>(() => new BitNumberFieldParams { Classes = new() { InputContainer = "fluent2-field" } }),
            new BitLazyParams<BitDatePickerParams>(() => new BitDatePickerParams { Classes = new() { InputContainer = "fluent2-field fluent2-date-field", Icon = "fluent2-date-icon", ClearButton = "fluent2-date-clear" } }),
            new BitLazyParams<BitDropdownParams<BitDropdownItem<string>, string>>(() => DropdownParameters<BitDropdownItem<string>, string>()),
            new BitLazyParams<BitDropdownParams<BitDropdownOption<string>, string>>(() => DropdownParameters<BitDropdownOption<string>, string>()),
            new BitLazyParams<BitMenuButtonParams>(() => new BitMenuButtonParams { Classes = new() { Callout = "fluent2-menu-popup", ItemButton = "fluent2-list-item" } }),
            new BitLazyParams<BitCheckboxParams>(() => new BitCheckboxParams { Classes = new() { Box = "fluent2-checkbox-box" } }),
            new BitLazyParams<BitToggleParams>(() => new BitToggleParams { Classes = new() { Button = "fluent2-toggle-track" } }),
            new BitLazyParams<BitMessageParams>(() => new BitMessageParams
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
            }),
            new BitLazyParams<BitSnackBarParams>(() => new BitSnackBarParams
            {
                Variant = BitVariant.Text,
                ShowIcon = true,
                Classes = new() { Title = "fluent2-status-text", Body = "fluent2-status-text", DismissButton = "fluent2-status-dismiss" }
            }),
            new BitLazyParams<BitShimmerParams>(() => new BitShimmerParams { Classes = new() { ShimmerWrapper = "fluent2-stencil" } }),
            new BitLazyParams<BitDialogParams>(() => new BitDialogParams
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
            }),
            new BitLazyParams<BitNavParams>(() => new BitNavParams { Classes = navClasses }),
            new BitLazyParams<BitNavPanelParams>(() => new BitNavPanelParams { NavClasses = navClasses }),
            new BitLazyParams<BitPivotParams>(() => new BitPivotParams { Classes = new() { HeaderItem = "fluent2-tab" } }),
            new BitLazyParams<BitOtpInputParams>(() => new BitOtpInputParams { Classes = new() { Input = "fluent2-input" } }),
            new BitLazyParams<BitColorPickerParams>(() => new BitColorPickerParams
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
            }),
            new BitLazyParams<BitCarouselParams>(() => new BitCarouselParams { Classes = new() { Buttons = "fluent2-carousel-button", ButtonIcons = "fluent2-carousel-button-icon" } }),
            new BitLazyParams<BitPhoneInputParams>(() => new BitPhoneInputParams { Classes = new() { FieldGroup = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } }),
            new BitLazyParams<BitTimeZonePickerParams>(() => new BitTimeZonePickerParams { Classes = new() { Field = "fluent2-field", List = "fluent2-list", Item = "fluent2-list-item" } }),
            new BitLazyParams<BitMarkdownEditorParams>(() => new BitMarkdownEditorParams { Classes = new() { Root = "fluent2-field" } }),
            new BitLazyParams<BitRichTextEditorParams>(() => new BitRichTextEditorParams { Classes = new() { Root = "fluent2-field" } }),
            new BitLazyParams<BitAccentColorSwitcherParams>(() => new BitAccentColorSwitcherParams { Classes = new() { Swatch = "fluent2-swatch", ActiveSwatch = "fluent2-swatch-selected" } }),
            new BitLazyParams<BitNavBarParams>(() => new BitNavBarParams
            {
                Indicator = BitNavBarIndicator.Line,
                Classes = new() { Item = "fluent2-navbar-item", SelectedItem = "fluent2-navbar-selected bit-icon-filled" }
            })
        ];
    }

    //#if (signalR == true)
    public static IEnumerable<IBitComponentParams> CreateAiChatParameters() =>
    [
        new BitAiPromptInputParams { Classes = new() { Root = "fluent2-field" } },
        new BitAiChatParams { Classes = new() { EmptyState = new() { Suggestions = "fluent2-own-colors" }, ScrollToLatest = new() { Root = "fluent2-own-colors" } } },
        new BitAiEmptyStateParams { Classes = new() { Suggestions = "fluent2-own-colors" } },
        new BitAiScrollToLatestParams { Classes = new() { Root = "fluent2-own-colors" } },
        new BitAiToolApprovalParams { Classes = new() { Actions = "fluent2-own-colors" } }
    ];
    //#endif

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Container = "fluent2-field", Callout = "fluent2-list", ItemButton = "fluent2-list-item" } };
}
