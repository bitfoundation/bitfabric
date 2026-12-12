using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

public partial class Announcement
{
    [Inject] private ExtensionAnnouncement Source { get; set; } = default!;

    private string? markdown;

    protected override async Task OnInitializedAsync()
    {
        markdown = await Source.GetAsync(ExtensionLanguage.Current);
    }
}
