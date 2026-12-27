namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>What several tabs of a project's page pass to their components.</summary>
public static class ProjectStyles
{
    /// <summary>A dropdown whose label sits level with the ones of the text fields beside it.</summary>
    public static readonly BitDropdownClassStyles Dropdown = new() { Label = "line-height:1.25rem" };

    /// <summary>The same, as wide as its text: without its text box's round corners, which cut the last letter.</summary>
    public static readonly BitDropdownClassStyles FitDropdown = new() { Label = Dropdown.Label, TextContainer = "border-radius:0" };

    /// <summary>A strip of tabs whose first text starts where the page does; its padding hangs outside.</summary>
    public static readonly BitPivotClassStyles Tabs = new() { Header = "margin-inline-start:-0.5rem" };

    /// <summary>A date range whose label sits level with the ones of the fields beside it.</summary>
    public static readonly BitDateRangePickerClassStyles DateRange = new() { Label = "padding-block:0.3125rem;line-height:1.25rem" };

    /// <summary>A time zone that reads as the fields around it: its label, where its text starts, and a chevron for its small triangle.</summary>
    public static readonly BitTimeZonePickerClassStyles TimeZone = new()
    {
        Root = "--bit-TimeZonePicker-padding:0 0.5rem",
        Label = "line-height:1.25rem",
        Caret = "width:0.46875rem;height:0.46875rem;margin:0 0.328125rem 0.21875rem;border-width:0 1px 1px 0;border-color:currentColor;transform:rotate(45deg)"
    };

    /// <summary>A field whose value, such as an address, runs left to right in every language, under a label that doesn't.</summary>
    public static readonly BitTextFieldClassStyles LeftToRight = new() { FieldGroup = "direction:ltr" };
}
