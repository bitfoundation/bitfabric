using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

/// <summary>
/// Which native apps get set up on this computer now (Q30), each with what it adds to the download and the time, and the
/// computer itself, which decides the install line and the apps it can build.
/// </summary>
public partial class NewProjectDevicesQuestion
{
    [Parameter] public string HeadingElement { get; set; } = "h2";

    /// <summary>
    /// Whether a switched-on app says it can be set up later instead, with a link to the page that does that. The new project
    /// page offers it; that page itself, which shows this question too, doesn't.
    /// </summary>
    [Parameter] public bool OffersLater { get; set; } = true;

    /// <summary>The page that sets up a project that already exists, with this app picked. It opens beside the wizard, which keeps its answers.</summary>
    private static string LaterUrl(NewProjectDevice device) => $"{LandingCultures.GetCurrentCultureUrl(LandingRoutes.SetupProject)}?devices={device.ToString().ToLowerInvariant()}";

    private string DeviceNote(NewProjectDevice device) => (device, Answers.CanBuild(device)) switch
    {
        (NewProjectDevice.Android, _) => Localizer[nameof(LandingStrings.NewProjectDeviceAndroidNote)],
        (NewProjectDevice.Ios, true) when Answers.Computer is NewProjectComputer.Windows => Localizer[nameof(LandingStrings.NewProjectDeviceIosNoteOnWindows)],
        (NewProjectDevice.Ios, true) => Localizer[nameof(LandingStrings.NewProjectDeviceIosNote)],
        (NewProjectDevice.Ios, false) => Localizer[nameof(LandingStrings.NewProjectDeviceIosNeedsMac)],
        (NewProjectDevice.Windows, true) => Localizer[nameof(LandingStrings.NewProjectDeviceWindowsNote)],
        (NewProjectDevice.Windows, false) => Localizer[nameof(LandingStrings.NewProjectDeviceWindowsNeedsPc)],
        (_, true) => Localizer[nameof(LandingStrings.NewProjectDeviceMacNote)],
        _ => Localizer[nameof(LandingStrings.NewProjectDeviceMacNeedsMac)]
    };
}
