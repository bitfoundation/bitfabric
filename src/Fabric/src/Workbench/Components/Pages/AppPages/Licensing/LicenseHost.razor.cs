using Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing.Data;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing;

/// <summary>
/// Hosts the app's license page, which reads the project from the link bit prints, so the host puts a sample link in its
/// address: whole, or without what the Link switch says. The Pressed switch presses the page's button, for the license or
/// the refusal the license stand-in answers with (See WorkbenchLicenseController).
/// </summary>
public partial class LicenseHost
{
    public const string LinkSwitch = "link";
    public const string LinkWithoutCode = "no-code";
    public const string LinkWithoutCommit = "no-commit";
    public const string LinkWithAnotherName = "name";
    public const string NoLink = "none";

    public const string PressSwitch = "press";
    public const string Pressed = "get";

    private bool isPressed;

    private string? Link => Scenario.GetSwitch(LinkSwitch);

    protected override IReadOnlyDictionary<string, object?> QueryOfSwitches() => Link is NoLink
        ? new Dictionary<string, object?>()
        : new Dictionary<string, object?>
        {
            ["project"] = Link is LinkWithAnotherName ? "your-app" : "YourApp",
            ["id"] = "7c1f0b52-3d6e-4a8f-9b21-5e4d8c7a6f10",
            ["commit"] = Link is LinkWithoutCommit ? null : "4be1f0c9d27a5538e6a1c04f7b92d3e85a6c1f07",
            ["code"] = Link is LinkWithoutCode ? null : "q3VtX9_aLk2Rz7-WmB4sYc0d"
        };

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // Someone in no team names one first, so the button waits for them.
        if (IsReady is false || isPressed || Scenario.GetSwitch(PressSwitch) is not Pressed || Scenario.GetSwitch(WorkbenchLicenseController.TeamsSwitch) is WorkbenchLicenseController.NoTeam)
            return;

        isPressed = true;
        await Press(".license-form button[type='submit']");
    }
}
