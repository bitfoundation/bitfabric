//+:cnd:noEmit

namespace Boilerplate.Client.Core.Infrastructure.Services;

public abstract partial class ClientExceptionHandlerBase : SharedExceptionHandler
{
    [AutoInject] protected readonly PubSubService PubSubService = default!;
    [AutoInject] protected readonly SnackBarService SnackBarService = default!;
    [AutoInject] protected readonly ITelemetryContext TelemetryContext = default!;
    [AutoInject] protected readonly BitMessageBoxService MessageBoxService = default!;
    [AutoInject] protected readonly ILogger<ClientExceptionHandlerBase> Logger = default!;

    public void Handle(Exception exception,
        ExceptionDisplayKind displayKind = ExceptionDisplayKind.Default,
        Dictionary<string, object?>? parameters = null,
        [CallerLineNumber] int lineNumber = 0,
        [CallerMemberName] string memberName = "",
        [CallerFilePath] string filePath = "")
    {
        parameters ??= [];

        parameters[nameof(filePath)] = filePath;
        parameters[nameof(memberName)] = memberName;
        parameters[nameof(lineNumber)] = lineNumber;

        Handle(exception, displayKind, parameters);
    }

    protected virtual void Handle(Exception exception,
        ExceptionDisplayKind displayKind,
        Dictionary<string, object?> parameters)
    {
        parameters = TelemetryContext.ToDictionary(parameters);

        foreach (var item in GetExceptionData(exception))
        {
            parameters[item.Key] = item.Value;
        }

        var isDevEnv = AppEnvironment.IsDevelopment();

        // The same marks ApiServerExceptionHandler puts on the request's span, so AppBelemetryProcessor samples an
        // expected error the way the server does, and keeps every unexpected one.
        if (exception is KnownException)
        {
            parameters["HasKnownException"] = "true";
        }
        else if (IsTransientException(exception))
        {
            parameters["HasTransientException"] = "true";
        }

        using (var scope = Logger.BeginScope(parameters.ToDictionary(i => i.Key, i => i.Value ?? string.Empty)))
        {
            var exceptionMessageToLog = GetExceptionMessageToLog(exception);

            if (exception is KnownException)
            {
                Logger.LogError(exception, exceptionMessageToLog);
            }
            else if (IsTransientException(exception))
            {
                // Same ladder as ApiServerExceptionHandler: a transient failure that reached this handler without
                // being wrapped by ExceptionDelegatingHandler (a background HttpRequestException, a SignalR
                // reconnect) is weather, not a bug - Critical is reserved for the unexpected.
                Logger.LogWarning(exception, exceptionMessageToLog);
            }
            else
            {
                Logger.LogCritical(exception, exceptionMessageToLog);
            }
        }

        string exceptionMessageToShow = GetExceptionMessageToShow(exception);

        // The number the server's log entry of the failed request carries. "?" stands for a request no answer came to.
        if (exception is not KnownException && isDevEnv is false && parameters.GetValueOrDefault("RequestId") is string requestId && requestId is not "?")
        {
            exceptionMessageToShow += $" {Localizer[nameof(AppStrings.ErrorNumber), requestId]}";
        }

        if (displayKind is ExceptionDisplayKind.Default)
        {
            displayKind = GetDisplayKind(exception);
        }

        if (displayKind is ExceptionDisplayKind.NonInterrupting)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.Error)], exceptionMessageToShow);
        }
        else if (displayKind is ExceptionDisplayKind.Interrupting)
        {
            _ = MessageBoxService.Show(Localizer[nameof(AppStrings.Error)], exceptionMessageToShow);
        }
        else if (displayKind is ExceptionDisplayKind.None && isDevEnv)
        {
            Debugger.Break();
        }
    }

    /// <summary>
    /// For what the app does by itself. Nobody pressed anything, so there is no box to close, and a lost connection shows
    /// on the user's picture alone.
    /// </summary>
    public void HandleInBackground(Exception exception,
        [CallerLineNumber] int lineNumber = 0,
        [CallerMemberName] string memberName = "",
        [CallerFilePath] string filePath = "")
    {
        Handle(exception, exception is TransientException ? ExceptionDisplayKind.None : ExceptionDisplayKind.NonInterrupting, null, lineNumber, memberName, filePath);
    }

    private ExceptionDisplayKind GetDisplayKind(Exception exception)
    {
        if (exception is TransientException)
            return ExceptionDisplayKind.NonInterrupting;

        if (exception is UnauthorizedException)
            return ExceptionDisplayKind.NonInterrupting;

        return ExceptionDisplayKind.Interrupting;
    }

    public override bool IgnoreException(Exception exception)
    {
        // JSDisconnectedException: a Blazor Server circuit whose browser tab is gone, closed or reloaded, can no longer
        // reach its JavaScript. Nothing went wrong, and there is no page left to show an error on.
        return exception is OperationCanceledException ||
            exception is TimeoutException ||
            exception is JSDisconnectedException || base.IgnoreException(exception);
    }
}

public enum ExceptionDisplayKind
{
    /// <summary>
    /// No error message is shown to the user.
    /// </summary>
    None,
    /// <summary>
    /// Requires the user to acknowledge the error (e.g., by tapping "OK").
    /// </summary>
    Interrupting,
    /// <summary>
    /// Shows an auto-dismissed message (e.g., a snack bar)
    /// </summary>
    NonInterrupting,
    /// <summary>
    /// Automatically selects the exception display type based on the exception type. <see cref="ClientExceptionHandlerBase.GetDisplayKind(Exception)"/>
    /// </summary>
    Default
}
