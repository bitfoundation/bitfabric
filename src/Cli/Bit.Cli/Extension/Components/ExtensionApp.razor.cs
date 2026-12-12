using System.Text;
using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components;

public partial class ExtensionApp
{
    [Inject] private VsCodeHost Host { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>The side bar's own background for the view, the editor's for the bit tab.</summary>
    private string Surface => Navigation.ToBaseRelativePath(Navigation.Uri).StartsWith("side", StringComparison.OrdinalIgnoreCase) ? "side" : "tab";

    /// <summary>The theme's colors as VS Code gave them last, so a page that opens later starts in them rather than flashing others.</summary>
    private MarkupString ThemeStyle
    {
        get
        {
            var style = new StringBuilder(":root{");

            foreach (var (name, value) in Host.Theme.Vars)
            {
                if (name.StartsWith("--vscode-", StringComparison.Ordinal) && value.IndexOfAny(['<', '>', '{', '}', ';']) < 0)
                {
                    style.Append(name).Append(':').Append(value).Append(';');
                }
            }

            return new MarkupString(style.Append('}').ToString());
        }
    }
}
