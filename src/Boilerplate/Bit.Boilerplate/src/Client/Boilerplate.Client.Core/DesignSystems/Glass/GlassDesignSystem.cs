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
        BitNavClassStyles navClasses = new() { Item = "glass-sidebar-item", SelectedItemContainer = "glass-sidebar-selected" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "glass-button" } },
            new BitActionButtonParams { Classes = new() { Root = "glass-plain-button" } },
            new BitToggleButtonParams { Classes = new() { Root = "glass-button glass-toggle-button" } },
            new BitTextFieldParams { Classes = new() { FieldGroup = "glass-field" } },
            new BitSearchBoxParams { Classes = new() { InputContainer = "glass-search" } },
            new BitNumberFieldParams { Classes = new() { InputContainer = "glass-field", ButtonsContainer = "glass-stepper", IncrementButton = "glass-stepper-button", DecrementButton = "glass-stepper-button" } },
            new BitDatePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-popover" } },
            new BitDateRangePickerParams { Classes = new() { InputContainer = "glass-field", Callout = "glass-md glass-popover" } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitMenuButtonParams { Classes = new() { Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } },
            new BitDropMenuParams { Classes = new() { Callout = "glass-md glass-menu" } },
            new BitToggleParams { Classes = new() { Root = "glass-switch", Checked = "glass-switch-on", Thumb = "glass-switch-knob" } },
            new BitSliderParams { Classes = new() { Root = "glass-slider", Thumb = "glass-slider-knob" } },
            new BitPivotParams { Classes = new() { Header = "glass-segmented", HeaderItem = "glass-segment" } },
            new BitNavBarParams { Indicator = BitNavBarIndicator.None, Justified = true, Classes = new() { Root = "glass-sm glass-tab-bar", ItemWrapper = "glass-tab-wrapper", Item = "glass-tab", SelectedItem = "glass-tab-selected", Footer = "glass-tab-footer" } },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { NavClasses = navClasses, Classes = new() { Root = "glass-sidebar" }, SearchBoxClasses = new() { InputContainer = "glass-sidebar-search" } },
            new BitDialogParams { Classes = new() { Container = "glass-lg glass-alert", ButtonsContainer = "glass-alert-buttons" } },
            new BitPanelParams { Classes = new() { Container = "glass-lg glass-sheet glass-panel" } },
            new BitModalParams { Classes = new() { Content = "glass-lg glass-sheet" } },
            new BitSnackBarParams { Classes = new() { Container = "glass-md glass-snackbar" } },
            new BitScrollToTopParams { Classes = new() { Root = "glass-sm" } },
            new BitMessageParams { Variant = BitVariant.Text, Tinted = true }
        ];
    }

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Container = "glass-field", Callout = "glass-md glass-menu", ItemButton = "glass-menu-item" } };
}
