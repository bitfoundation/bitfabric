//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Common;

public partial class AskAssistantButton
{
    [AutoInject] private ClientCoreSettings settings = default!;

    [Parameter] public string? Class { get; set; }

    [Parameter] public BitVariant? Variant { get; set; }

    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>What the button says in place of "Ask {0}", with {0} for the assistant's name.</summary>
    [Parameter] public string? Text { get; set; }

    //#if (multitenant == true)
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif

    private string AssistantName =>
        //#if (multitenant == true)
        TenantProfile?.AssistantName ??
        //#endif
        settings.AssistantName;
}
