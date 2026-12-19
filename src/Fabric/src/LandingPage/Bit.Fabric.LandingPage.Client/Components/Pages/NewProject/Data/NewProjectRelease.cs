using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

/// <summary>The release the wizard installs: bit CLI's version, the day it came out, and the computers its one-line installer is signed for.</summary>
public sealed record NewProjectRelease(string Version, DateOnly ReleasedOn, NewProjectComputer[] Installers)
{
    public static NewProjectRelease Current { get; } = new("11.1.0", new(2026, 12, 10), [NewProjectComputer.Windows, NewProjectComputer.MacOs, NewProjectComputer.Linux]);

    public bool HasInstaller(NewProjectComputer computer) => Installers.Contains(computer);
}
