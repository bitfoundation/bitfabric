namespace Boilerplate.Workbench.Components.Preview;

/// <summary>An option of the app's bottom bar in a view, marked by its page's address here too (See WorkbenchComponentActivator).</summary>
public sealed class PreviewNavBarOption : BitNavBarOption
{
    [Inject] private NavigationManager NavigationManager { get; set; } = default!;

    // The bar looks for the option of the page shown as soon as one is there.
    protected override Task OnInitializedAsync()
    {
        AddAddress();

        return base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        AddAddress();

        base.OnParametersSet();
    }

    private void AddAddress() => AdditionalUrls = [.. (AdditionalUrls ?? []).Union(WorkbenchUrls.PreviewOf(Url, NavigationManager))];
}
