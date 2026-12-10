using System.Net;
using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

public partial class AiPicker
{
    private bool showMore;
    private bool isChanging;

    private IEnumerable<AiOption> Shown => AiCatalog.All.Where(ai => ai.IsMore is false || showMore || Project.PickedAi == ai.Key);

    /// <summary>The AIs behind Show more, each name in bold, in a sentence a translation may order its own way.</summary>
    private MarkupString MoreNote
    {
        get
        {
            var names = AiCatalog.All.Where(ai => ai.IsMore).Select(ai => (object)$"<b>{WebUtility.HtmlEncode(ai.Name)}</b>").ToArray();
            return new MarkupString(string.Format(WebUtility.HtmlEncode(L["To install {0}, {1}, {2}, {3} or {4}, press Show more."]), names));
        }
    }

    private async Task Pick(AiOption ai)
    {
        await Actions.PickAsync(ai);
        isChanging = false;
    }

    private async Task AddOwnModel()
    {
        await Actions.AddOwnModelAsync();
        isChanging = false;
    }

    private async Task Install(AiOption ai)
    {
        await Actions.InstallAsync(ai);
        isChanging = false;
    }
}
