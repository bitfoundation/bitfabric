namespace Boilerplate.Client.Core.Components.Pages;

public partial class TermsPage
{
    private string? report;

    private async Task Update() => await JSRuntime.InvokeVoidAsync("BitBswup.forceRefresh");

    protected override async Task OnAfterFirstRenderAsync()
    {
        PerfMarks.Mark("page-rendered");
        report = await PerfMarks.Report(JSRuntime);
        StateHasChanged();
        await base.OnAfterFirstRenderAsync();
    }
}
