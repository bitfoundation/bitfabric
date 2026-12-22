namespace Boilerplate.Client.Core.Components.Common;

/// <summary>Stands where a list or a card would have been when its data couldn't be loaded, and offers to try again.</summary>
public partial class LoadFailedMessage
{
    [Parameter] public string? Style { get; set; }

    [Parameter, EditorRequired] public EventCallback OnRetry { get; set; }
}
