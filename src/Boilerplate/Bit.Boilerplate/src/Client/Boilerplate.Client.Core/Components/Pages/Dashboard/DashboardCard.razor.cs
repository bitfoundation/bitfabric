namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

/// <summary>The frame of a dashboard widget: its title, what it counts, and placeholders until its data arrives.</summary>
public partial class DashboardCard
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter] public string? Subtitle { get; set; }

    /// <summary>Shown at the end of the title's row, such as a link to the full list.</summary>
    [Parameter] public RenderFragment? Actions { get; set; }

    [Parameter] public bool IsLoading { get; set; }

    /// <summary>The placeholders that hold the content's shape while it loads; one block when not given.</summary>
    [Parameter] public RenderFragment? Placeholder { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
