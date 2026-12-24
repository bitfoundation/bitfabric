namespace Boilerplate.Client.Web.Infrastructure.Services;

public partial class WebClientExceptionHandler : ClientExceptionHandlerBase
{
    protected override void Handle(Exception exception, ExceptionDisplayKind displayKind, Dictionary<string, object?> parameters)
    {
        exception = UnWrapException(exception);

        if (IgnoreException(exception))
            return;

        base.Handle(exception, displayKind, parameters);
    }

    public override bool IgnoreException(Exception exception)
    {
        // The .NET runtime rejects each JavaScript promise it cancels with one of these, AbortError for a fetch, and a task left
        // behind faults with nothing awaiting it: a cancellation, not an error.
        return (exception is System.Runtime.InteropServices.JavaScript.JSException jsException &&
                (jsException.Message is "Error: OperationCanceledException" || jsException.Message.StartsWith("AbortError", StringComparison.Ordinal))) ||
            base.IgnoreException(exception);
    }
}
