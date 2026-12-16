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
        BitNavClassStyles navClasses = new() { SelectedItemContainer = "fluent2-nav-selected", SelectedItem = "fluent2-nav-selected-text" };

        return
        [
            new BitButtonParams { Classes = new() { Root = "fluent2-button", Primary = "fluent2-control-text" } },
            new BitActionButtonParams { Classes = new() { Root = "fluent2-subtle-button" } },
            new BitToggleButtonParams { Classes = new() { Root = "fluent2-button", Text = "fluent2-control-text" } },
            new BitTextFieldParams { Classes = new() { FieldGroup = "fluent2-field" } },
            new BitSearchBoxParams { Classes = new() { InputContainer = "fluent2-field" } },
            new BitNumberFieldParams { Classes = new() { InputContainer = "fluent2-field" } },
            new BitDatePickerParams { Classes = new() { InputContainer = "fluent2-field" } },
            DropdownParameters<BitDropdownItem<string>, string>(),
            DropdownParameters<BitDropdownOption<string>, string>(),
            new BitMenuButtonParams { Classes = new() { ItemButton = "fluent2-list-item" } },
            new BitMessageParams
            {
                Variant = BitVariant.Outline,
                Tinted = true,
                Classes = new() { Root = "fluent2-message", ContentContainer = "fluent2-status-text" }
            },
            new BitSnackBarParams
            {
                Variant = BitVariant.Text,
                ShowIcon = true,
                Classes = new() { Title = "fluent2-status-text", Body = "fluent2-status-text" }
            },
            new BitNavParams { Classes = navClasses },
            new BitNavPanelParams { NavClasses = navClasses },
            new BitPivotParams { Classes = new() { HeaderItem = "fluent2-tab" } }
        ];
    }

    // A dropdown takes the params of its own item and value types, so only the string ones the template's dropdowns use get these.
    private static BitDropdownParams<TItem, TValue> DropdownParameters<TItem, TValue>() where TItem : class, new()
        => new() { Classes = new() { Container = "fluent2-field", Callout = "fluent2-list", ItemButton = "fluent2-list-item" } };
}
