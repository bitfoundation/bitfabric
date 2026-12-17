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
        // The .NET runtime rejects each JavaScript promise it cancels, a fetch or a WebSocket it aborts among them, with this
        // error, and a task left behind faults with nothing awaiting it: a cancellation, not an error.
        return exception is System.Runtime.InteropServices.JavaScript.JSException { Message: "Error: OperationCanceledException" } ||
            base.IgnoreException(exception);
    }
}
