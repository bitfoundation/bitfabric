using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

/// <summary>Where loading the release stands.</summary>
public enum NewProjectLoadStatus
{
    Loading,
    Ready,
    Failed
}
