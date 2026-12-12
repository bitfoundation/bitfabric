namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>A card of the Extras section's kanban board: its title, and the key of the column it is in, which moving it changes.</summary>
public sealed class ExtrasTask(string title, string status)
{
    public string Title { get; } = title;

    public string Status { get; set; } = status;
}
