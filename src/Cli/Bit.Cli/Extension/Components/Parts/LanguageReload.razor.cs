using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

public partial class LanguageReload : IDisposable
{
    [Inject] private ExtensionProject Project { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override void OnInitialized() => Project.LanguageChanged += Reload;

    private void Reload() => _ = InvokeAsync(() => Navigation.NavigateTo(Navigation.Uri, forceLoad: true));

    public void Dispose()
    {
        Project.LanguageChanged -= Reload;
        GC.SuppressFinalize(this);
    }
}
