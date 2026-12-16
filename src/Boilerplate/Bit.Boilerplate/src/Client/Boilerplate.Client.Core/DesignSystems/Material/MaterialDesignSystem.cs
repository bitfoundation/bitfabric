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

    public static IEnumerable<IBitComponentParams> CreateParameters()
    {
        BitNavClassStyles navClasses = new() { Item = "m3-nav-item", SelectedItemContainer = "m3-nav-selected" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "m3-button" } },
            new BitActionButtonParams { Classes = new() { Root = "m3-button" } },
            new BitToggleButtonParams { Classes = new() { Root = "m3-button m3-toggle-button" } },
            new BitTextFieldParams { Classes = new() { Root = $"m3-field {FieldVariant}", InputWrapper = "m3-field-wrapper", Label = "m3-field-label", FieldGroup = "m3-field-box" } },
            new BitSearchBoxParams { Classes = new() { InputContainer = "m3-search" } },
            new BitNumberFieldParams { Classes = new() { InputContainer = "m3-field-box" } },
            new BitDatePickerParams { Classes = new() { InputContainer = "m3-field-box" } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitMenuButtonParams { Classes = new() { ItemButton = "m3-menu-item" } },
            new BitToggleParams { Classes = new() { Root = "m3-switch", Checked = "m3-switch-checked" } },
            new BitMessageParams { Variant = BitVariant.Text, Tinted = true, Classes = new() { Root = "m3-message" } },
            new BitSnackBarParams { Classes = new() { Container = "m3-snackbar" } },
            new BitNavBarParams { Indicator = BitNavBarIndicator.Pill, Classes = new() { ItemIconContainer = "m3-navbar-icon", ItemText = "m3-navbar-text", SelectedItem = "m3-navbar-selected" } },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { NavClasses = navClasses },
            new BitPivotParams { Classes = new() { HeaderItem = "m3-tab" } },
            new BitSliderParams { Classes = new() { Thumb = "m3-slider-thumb" } },
            new BitProgressParams { Classes = new() { Root = "m3-progress", BarContainer = "m3-progress-bars", Bar = "m3-progress-bar" } },
            new BitCardParams { Classes = new() { Root = "m3-surface-low" } },
            new BitPanelParams { Classes = new() { Root = "m3-surface-low" } },
            new BitDialogParams { Classes = new() { Root = "m3-surface-high" } },
            new BitModalParams { Classes = new() { Root = "m3-surface-high" } }
        ];
    }

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Container = "m3-field-box", Callout = "m3-menu", ItemButton = "m3-menu-item" } };
}
