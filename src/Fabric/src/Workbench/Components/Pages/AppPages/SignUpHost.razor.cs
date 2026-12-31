using Bit.Fabric.Client.Core;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages;

public partial class SignUpHost
{
    [AutoInject] private ClientCoreSettings settings = default!;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        settings.FeatureSwitches.SignUp = Scenario.GetSwitch(SignInHost.SignUpSwitch) is not SignInHost.SignUpClosed;
    }
}
