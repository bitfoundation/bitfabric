namespace Boilerplate.Client.Core.Components.Common;

/// <summary>Shows its content to whoever a feature switch lets use it (See <see cref="FeatureSwitches"/>), following sign-in and sign-out.</summary>
public partial class FeatureView
{
    [Parameter, EditorRequired] public FeatureAccess Access { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool isShown;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        isShown = Access.Allows((await AuthenticationStateTask).User);
    }
}
