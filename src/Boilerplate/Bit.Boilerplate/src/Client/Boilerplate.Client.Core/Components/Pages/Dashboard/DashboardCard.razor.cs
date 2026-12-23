namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class DashboardCard
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter] public string? Subtitle { get; set; }

    [Parameter] public RenderFragment? Actions { get; set; }

    [Parameter] public bool IsLoading { get; set; }

    [Parameter] public bool LoadFailed { get; set; }

    [Parameter] public EventCallback OnRetry { get; set; }

    [Parameter] public RenderFragment? Placeholder { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
