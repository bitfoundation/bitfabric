namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>A tile of the Extras section's dashboard: its title, the figure it shows, and the columns and rows it spans.</summary>
public sealed record ExtrasTile(string Title, string Value, int Columns = 1, int Rows = 1);
