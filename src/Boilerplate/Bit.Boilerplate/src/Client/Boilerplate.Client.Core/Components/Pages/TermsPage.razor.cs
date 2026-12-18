namespace Boilerplate.Client.Core.Components.Pages;

public partial class TermsPage
{
    public TermsPage() => PerfMarks.Mark("page-ctor");

    private string? report;

    protected override async Task OnInitAsync()
    {
        PerfMarks.Mark("page-init");
        await base.OnInitAsync();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        PerfMarks.Mark("page-rendered");
        report = await PerfMarks.Report(JSRuntime);
        StateHasChanged();
        await base.OnAfterFirstRenderAsync();
    }
}
