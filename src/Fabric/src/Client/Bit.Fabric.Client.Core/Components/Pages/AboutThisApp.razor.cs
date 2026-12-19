namespace Bit.Fabric.Client.Core.Components.Pages;

public partial class AboutThisApp
{
    /// <summary>The product's name, as the apps' About pages show it: never Bit.Fabric.</summary>
    public const string AppName = "bit Fabric";

    /// <summary>What the app tells of itself: each app's AppInfoCard.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;
}
