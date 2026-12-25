namespace Boilerplate.Client.Core.Components.Common;

public partial class ElevatedAccessModal
{
    /// <summary>Reports the outcome to the <see cref="ElevatedAccessService"/> that opened this modal.</summary>
    [Parameter] public Action<bool>? OnResult { get; set; }
}
