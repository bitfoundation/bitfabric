using Boilerplate.Shared.Infrastructure.Exceptions;

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class ErrorCardHost
{
    public const string PageKey = "error-card";

    public const string ErrorSwitch = "error";
    public const string UnknownError = "unknown";

    /// <summary>One whose message is written for the user, so the card shows it.</summary>
    public const string KnownError = "known";

    // A visitor never sees the exception's own text, which the card adds in Development.
    private static readonly IBitComponentParams[] cardParams = [new BitErrorBoundaryParams { Styles = new() { Exception = "display:none" } }];

    private Dictionary<string, object> failingPageParameters = default!;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        Exception error = Scenario.GetSwitch(ErrorSwitch) is KnownError
            ? new TransientException(AppLocalizer[nameof(AppStrings.TransientException)])
            : new InvalidOperationException("The error card's sample error.");

        failingPageParameters = new() { [nameof(FailingPage.Error)] = error };
    }

    private sealed class FailingPage : ComponentBase
    {
        [Parameter] public Exception Error { get; set; } = default!;

        protected override void OnInitialized() => throw Error;
    }
}
