namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>What the Surfaces section's BitModalService and BitPanelService samples show in the modal and the panel they open.</summary>
public partial class ThemeModalContent
{
    /// <summary>The heading; the modal's when not set.</summary>
    [Parameter] public string? Heading { get; set; }

    /// <summary>The text under the heading; the modal's when not set.</summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>Closes the modal or the panel this content was opened in.</summary>
    [Parameter] public Action? OnClose { get; set; }

    private void Close() => OnClose?.Invoke();
}
