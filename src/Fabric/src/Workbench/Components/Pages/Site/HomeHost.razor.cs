namespace Bit.Fabric.Workbench.Components.Pages.Site;

public partial class HomeHost
{
    /// <summary>What of the page and of the site's bar stands open.</summary>
    public const string OpenSwitch = "open";

    private bool isOpened;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (isOpened || IsPrerendering)
            return;

        isOpened = true;

        // Below 60rem the sections are in the sheet the menu button opens.
        var isWide = Scenario.DevicePreset.GetViewport(Scenario.Rotated).Width >= 960;

        foreach (var selector in (string[])(Scenario.GetSwitch(OpenSwitch) switch
        {
            "question" => [".ah-faq-item button"],
            "film" => [".ah-card-info"],
            "stories" => [".rn-pill"],
            "fact-check" => [".afc-toggle"],
            "menu" => [isWide ? ".top-bar .sections button" : ".top-bar .menu-button"],
            "section" => isWide ? [".top-bar .sections button"] : [".top-bar .menu-button", ".sheet button"],
            _ => []
        }))
        {
            await Press(selector);
        }
    }
}
