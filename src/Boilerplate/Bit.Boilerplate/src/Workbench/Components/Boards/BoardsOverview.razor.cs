namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// The Boards section's overview, itself a board (<see cref="BoardFrame"/>): what a board is, what to ask an agent for, and
/// each board as a card under its kind, with the day it last changed, whose time shows on hover in the viewer's time zone, and
/// its version, in the Workbench's language.
/// </summary>
public partial class BoardsOverview
{
    private TimeZoneInfo viewerTimeZone = TimeZoneInfo.Local;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && await WorkbenchTimes.ViewerTimeZone(JSRuntime, CurrentCancellationToken) is { } zone && zone.Id != viewerTimeZone.Id)
        {
            viewerTimeZone = zone;
            StateHasChanged();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    /// <summary>The day a board last changed, in the viewer's time zone, on the Gregorian calendar the boards' dates are written in.</summary>
    private string DateOf(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, viewerTimeZone).ToString("d MMM yyyy", WorkbenchTimes.Gregorian(CultureInfo.CurrentUICulture));

    /// <summary>The time a board last changed, in the viewer's time zone.</summary>
    private string TimeOf(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, viewerTimeZone).ToString("t", WorkbenchTimes.Gregorian(CultureInfo.CurrentUICulture));
}
