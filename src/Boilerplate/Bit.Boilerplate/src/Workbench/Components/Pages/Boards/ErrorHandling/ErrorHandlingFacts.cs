//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ErrorHandling;

/// <summary>An exception of the project's family (the family's visual): its name, the HTTP status an api answers with, and when to throw it.</summary>
public sealed record ErrorHandlingException(string Name, string? Status, string When);

/// <summary>An exception handler (the handlers' visual): its name, its project, and where it runs.</summary>
public sealed record ErrorHandlingHandler(string Name, string Project, string Runs);

/// <summary>A step of an exception's way from the server's throw to the client's catch (the journey's visual): where it runs, who does it, what it does.</summary>
public sealed record ErrorHandlingStep(string Where, string Who, string What);

/// <summary>
/// What the exceptions and error handling board shows, read from the code it points at. A project with the Admin module
/// also sees its categories' business rule; every project sees Identity's own exceptions, which every project has. The
/// excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class ErrorHandlingFacts
{
    public const string KnownExceptionFile = "src/Shared/Infrastructure/Exceptions/KnownException.cs";
    public const string NotFoundFile = "src/Shared/Infrastructure/Exceptions/ResourceNotFoundException.cs";
    public const string SharedHandlerFile = "src/Shared/Infrastructure/Services/SharedExceptionHandler.cs";
    public const string ExceptionExtensionsFile = "src/Shared/Infrastructure/Extensions/ExceptionExtensions.cs";
    public const string KnownExceptionExtensionsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/KnownExceptionExtensions.cs";
    public const string ApiHandlerFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/ApiServerExceptionHandler.cs";
    public const string WebServerHandlerFile = "src/Server/Boilerplate.Server.Web/Infrastructure/Services/WebServerExceptionHandler.cs";
    public const string ClientHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/ClientExceptionHandlerBase.cs";
    public const string WebClientHandlerFile = "src/Client/Boilerplate.Client.Web/Infrastructure/Services/WebClientExceptionHandler.cs";
    public const string MauiHandlerFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiExceptionHandler.cs";
    public const string WindowsHandlerFile = "src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsExceptionHandler.cs";
    public const string DelegatingHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/ExceptionDelegatingHandler.cs";
    public const string ComponentBaseFile = "src/Client/Boilerplate.Client.Core/Components/AppComponentBase.cs";
    public const string ErrorBoundaryFile = "src/Client/Boilerplate.Client.Core/Components/AppErrorBoundary.razor.cs";
    public const string EmailConfirmationFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.EmailConfirmation.cs";
    public const string IdentityControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string SignInPanelFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Identity/SignIn/SignInPanel.razor";
    public const string SignInPanelCodeFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Identity/SignIn/SignInPanel.razor.cs";
    public const string ChangePasswordFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/ChangePasswordTab.razor.cs";
    public const string ElevatedAccessFile = "src/Client/Boilerplate.Client.Core/Components/Common/ElevatedAccessForm.razor.cs";
    public const string WebProgramFile = "src/Client/Boilerplate.Client.Web/Program.cs";
    public const string WebProgramServicesFile = "src/Client/Boilerplate.Client.Web/Program.Services.cs";
    public const string BelemetryProcessorFile = "src/Shared/Infrastructure/Services/AppBelemetryProcessor.cs";

    public static readonly GuideExcerpt MessageToShow = new(SharedHandlerFile, """
        protected string GetExceptionMessageToShow(Exception exception)
        {
            if (exception is KnownException)
                return exception.Message;

            if (AppEnvironment.IsDevelopment())
                return exception.ToString();

            return Localizer[nameof(AppStrings.UnknownException)];
        }
        """, [3, 4, 6, 7, 9]);

    public static readonly GuideExcerpt LogLevels = new(ApiHandlerFile, """
        if (exception is KnownException)
        {
            logger.LogError(exception, exceptionMessageToLog);
        }
        else if (IsTransientException(exception) || exception is BadHttpRequestException)
        {
            logger.LogWarning(exception, exceptionMessageToLog);
        }
        else
        {
            logger.LogCritical(exception, exceptionMessageToLog);
        }
        """, [3, 7, 11]);

    public static readonly GuideExcerpt KnownException = new(KnownExceptionFile, """
        public abstract partial class KnownException : ApplicationException
        {
            protected KnownException(string message)
                : base(message)
            {
                Key = message;
            }

            protected KnownException(LocalizedString message)
                : base(message.Value)
            {
                Key = message.Name;
            }

            public string? Key { get; set; }
            // ...
        }
        """, [6, 12, 15]);

    public static readonly GuideExcerpt NotFound = new(NotFoundFile, """
        public partial class ResourceNotFoundException : RestException
        {
            public ResourceNotFoundException()
                : base(nameof(AppStrings.ResourceNotFoundException))
            {
            }

            // ... the same constructors as KnownException's

            public override HttpStatusCode StatusCode => HttpStatusCode.NotFound;
        }
        """, [1, 4, 10]);

    public static readonly GuideExcerpt ConfirmEmail = new(EmailConfirmationFile, """
        var user = await userManager.FindByEmailAsync(request.Email!)
            ?? throw new BadRequestException(nameof(AppStrings.ExpiredToken)).WithData("Email", request.Email);

        // ...

        var expired = user.EmailTokenRequestedOn is null ||
                      (TimeProvider.GetUtcNow() - user.EmailTokenRequestedOn.Value) > AppSettings.Identity.EmailTokenLifetime;

        if (expired)
            throw new BadRequestException(nameof(AppStrings.ExpiredToken)).WithData("UserId", user.Id);
        """, [2, 10]);

    public static readonly GuideExcerpt StatusAndMessage = new(ApiHandlerFile, """
        statusCode = (int)(exception is RestException restExp ? restExp.StatusCode :
            exception is BadHttpRequestException badHttpRequestExp ? (HttpStatusCode)badHttpRequestExp.StatusCode :
            exception is BrokenCircuitException ? HttpStatusCode.ServiceUnavailable :
            HttpStatusCode.InternalServerError);

        var message = GetExceptionMessageToShow(exception);
        var exceptionKey = knownException?.Key ?? nameof(UnknownException);

        // ... logged here

        if (exception is KnownException && message == exceptionKey)
        {
            message = Localizer[message];
        }
        """, [1, 4, 6, 11, 13]);

    public static readonly GuideExcerpt ProblemJson = new("The response to a code asked for again too soon", """
        HTTP/1.1 429 Too Many Requests
        Request-Id: 0HN8K4T2QJ7VB:00000002
        Content-Type: application/json

        {
          "type": "Boilerplate.Shared.Infrastructure.Exceptions.TooManyRequestsException",
          "title": "You have already requested a elevated access token. Try again in 4 minutes",
          "status": 429,
          "instance": "POST /api/v1/User/SendElevatedAccessToken",
          "key": "WaitForElevatedAccessTokenRequestResendDelay",
          "traceId": "0HN8K4T2QJ7VB:00000002",
          "TryAgainIn": "00:04:12"
        }
        """, [2, 6, 10, 11, 12]);

    public static readonly GuideExcerpt CatchByType = new(ChangePasswordFile, """
        try
        {
            await userController.ChangePassword(model, CurrentCancellationToken);
            // ...
        }
        catch (ResourceValidationException exp)
        {
            validatorRef.DisplayErrors(exp);
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }
        """, [6, 8, 10, 12]);

    public static readonly GuideExcerpt CatchByKey = new(SignInPanelCodeFile, """
        catch (BadRequestException e) when (e.Key == nameof(AppStrings.UserIsNotConfirmed))
        {
            ShowOtpForNewUsers();
        }
        catch (KnownException e)
        {
            // ...
            webAuthnAssertion = null;
            SnackBarService.Error(e.Message);
        }
        """, [1]);

    public static readonly GuideExcerpt WithDataCalls = new("How WithData is called", """
        // One value
        exception.WithData("UserId", user.Id)

        // Several at once
        exception.WithData(new()
        {
            { "UserId", userId },
            { "ProductId", productId },
            { "Timestamp", DateTimeOffset.UtcNow }
        })
        """, [2, 5]);

    public static readonly GuideExcerpt WithExtensionDataCalls = new("How WithExtensionData is called", """
        // One value
        exception.WithExtensionData("TryAgainIn", tryAgainIn)

        // Several at once
        exception.WithExtensionData(new Dictionary<string, object?>
        {
            { "TryAgainIn", TimeSpan.FromMinutes(1) },
            { "RetryAfter", DateTimeOffset.UtcNow.AddMinutes(1) }
        })
        """, [2, 5]);

    public static readonly GuideExcerpt LockedOut = new(IdentityControllerFile, """
        if (signInResult.IsLockedOut)
            throw UserLockedOutException(user);

        // ...

        private BadRequestException UserLockedOutException(User user)
        {
            var tryAgainIn = (user.LockoutEnd! - TimeProvider.GetUtcNow()).Value;
            return new BadRequestException(Localizer[nameof(AppStrings.UserLockedOut),
                                                     tryAgainIn.Humanize(culture: CultureInfo.CurrentUICulture)])
                .WithData("UserId", user.Id)
                .WithExtensionData("TryAgainIn", tryAgainIn);
        }
        """, [11, 12]);

    public static readonly GuideExcerpt ReadExtensionData = new(ElevatedAccessFile, """
        try
        {
            var sentTo = await userController.SendElevatedAccessToken(CurrentCancellationToken);
            // ...
        }
        catch (TooManyRequestsException exp)
        {
            // One code per elevation window, so opening the form again lands here. Not an error to shout about.
            codeSent = true;
            deliveryMessage = Localizer[nameof(AppStrings.ElevatedAccessCodeAlreadySent)];

            if (exp.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn))
            {
                StartResendCountdown(tryAgainIn);
            }
        }
        """, [6, 12, 14]);

    public static readonly GuideExcerpt SealedLifecycle = new(ComponentBaseFile, """
        protected sealed override async Task OnInitializedAsync()
        {
            try
            {
                await base.OnInitializedAsync();
                await OnInitAsync();
            }
            catch (Exception exp)
            {
                HandleException(exp);
            }
        }

        protected virtual Task OnInitAsync()
        {
            return Task.CompletedTask;
        }
        """, [1, 6, 10, 14]);

    public static readonly GuideExcerpt LifecycleUse = new("How a component uses it", """
        public partial class MyComponent : AppComponentBase
        {
            protected override async Task OnInitAsync()
            {
                var data = await apiClient.GetData(CurrentCancellationToken);

                if (data is null)
                    throw new ResourceNotFoundException(); // Shown to the user; the component goes on working.
            }

            protected override async Task OnAfterFirstRenderAsync()
            {
                await JSRuntime.InvokeVoidAsync("initializeChart"); // A JavaScript error is caught here too.
            }
        }
        """, [3, 8, 11]);

    public static readonly GuideExcerpt WrapHandledRazor = new(SignInPanelFile, """
        <EditForm Model="model" OnSubmit="WrapHandled(DoSignIn)" novalidate>
            ...
            <BitButton OnClick="WrapHandled(PasswordlessSignIn)" ... />
            ...
            <BitButton OnClick="WrapHandled(() => SendOtp(resend: true))" ... />
        """, [1, 3, 5]);

    public static readonly GuideExcerpt WrapHandledForms = new("Every shape it takes", """
        <BitButton OnClick="WrapHandled(Save)">Save</BitButton>
        <BitButton OnClick="WrapHandled(async () => await Save())">Save</BitButton>
        <BitButton OnClick="WrapHandled((MouseEventArgs e) => HandleClick(e))">Click</BitButton>
        <BitOtpInput OnFill="WrapHandled(HandleContinue)" />
        <BitOtpInput OnFill="WrapHandled(async (string? otp) => await OnSignIn.InvokeAsync(otp))" />
        """, []);

    public static readonly GuideExcerpt DisplayKind = new(ClientHandlerFile, """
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
            return exception is OperationCanceledException ||
                exception is TimeoutException ||
                exception is JSDisconnectedException || base.IgnoreException(exception);
        }
        """, [3, 6, 9, 13, 14, 15]);

    public static readonly GuideExcerpt BoundaryHandle = new(ErrorBoundaryFile, """
        private void HandleError(Exception exception)
        {
            exception = exceptionHandler.UnWrapException(exception);

            message = exception is KnownException ? exception.Message : null;

            exceptionHandler.Handle(exception, ExceptionDisplayKind.None);
        }
        """, [5, 7]);

    public static readonly GuideExcerpt Unhandled = new(WebProgramFile, """
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject, reportedBy: nameof(AppDomain.UnhandledException), host);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogException(e.Exception, nameof(TaskScheduler.UnobservedTaskException), host);
            e.SetObserved();
        };

        // ...

        services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp, parameters: new()
        {
            { nameof(reportedBy), reportedBy }
        }, displayKind: AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
        """, [1, 2, 13]);

    public static readonly GuideExcerpt Registration = new(WebProgramServicesFile, """
        services.AddScoped<ClientExceptionHandlerBase, WebClientExceptionHandler>();
        services.AddScoped<SharedExceptionHandler>(sp => sp.GetRequiredService<ClientExceptionHandlerBase>());
        """, [1, 2]);

    public static readonly GuideExcerpt CrashlyticsUse = new("MauiExceptionHandler, once Firebase Crashlytics is installed in Client.Maui", """
        protected override void Handle(Exception exception, ExceptionDisplayKind displayKind, Dictionary<string, object?> parameters)
        {
            exception = UnWrapException(exception);

            if (IgnoreException(exception))
                return;

            FirebaseCrashlytics.Instance.RecordException(exception);

            base.Handle(exception, displayKind, parameters);
        }
        """, [8]);

    public static readonly GuideExcerpt WebServerHandler = new(WebServerHandlerFile, """
        public partial class WebServerExceptionHandler : ClientExceptionHandlerBase
        {
            protected override void Handle(Exception exception, ExceptionDisplayKind displayKind, Dictionary<string, object?> parameters)
            {
                // ...
                if (httpContextAccessor.HttpContext is not null && httpContextAccessor.HttpContext.Response.HasStarted is false)
                {
                    // ... By setting the status code here, we ensure that a faulted response is not cached.
                    var statusCode = (int)(exception is RestException restExp ? restExp.StatusCode : HttpStatusCode.InternalServerError);
                    httpContextAccessor.HttpContext.Response.StatusCode = statusCode;
                }

                base.Handle(exception, displayKind, parameters);
            }
        }
        """, [1, 9, 13]);

    //#if (module == "Admin")
    public const string CategoryControllerFile = "src/Server/Boilerplate.Server.Api/Features/Categories/CategoryController.cs";

    public static readonly GuideExcerpt BusinessRule = new(CategoryControllerFile, """
        [HttpDelete("{id}/{version}")]
        public async Task Delete(Guid id, long version, CancellationToken cancellationToken)
        {
            if (await DbContext.Products.AnyAsync(p => p.CategoryId == id, cancellationToken))
            {
                throw new BadRequestException(Localizer[nameof(AppStrings.CategoryNotEmpty)]);
            }
            // ...
        }
        """, [4, 6]);
    //#endif

    /// <summary>The family, as the family's visual draws it: what derives from RestException, and what from KnownException directly.</summary>
    public static readonly ErrorHandlingException[] RestFamily =
    [
        new("BadRequestException", "400", "the request can't be done as asked: an expired token, a rule it breaks"),
        new("ResourceValidationException", "400", "a value fails a rule only the server can check; it carries a message per field, which the form shows beside each one"),
        new("UnauthorizedException", "401", "the caller has to sign in, or their credentials are wrong"),
        new("ForbiddenException", "403", "the caller is signed in but may not do this"),
        new("ResourceNotFoundException", "404", "the row asked for doesn't exist, or isn't the caller's"),
        new("ConflictException", "409", "a save lost a race to another one: its Version is stale (AppDbContext throws it for you)"),
        new("TooManyRequestsException", "429", "the caller has to wait, like before another code is sent"),
        new("ClientNotSupportedException", "400", "the server's answer to an app older than it accepts: the client starts a force update, and it's never logged")
    ];

    public static readonly ErrorHandlingException[] DirectFamily =
    [
        new("DomainLogicException", null, "a business rule fails where no api answers, like in the client"),
        new("TransientException", null, "a call fails for a reason that may pass, like the connection; the client throws it for you")
    ];

    public static readonly ErrorHandlingStep[] Journey =
    [
        new("Server", "Your code", "throws a known exception"),
        new("Server", "ApiServerExceptionHandler", "logs it with the request's context, picks the status code, translates the message"),
        new("Wire", "Problem details", "JSON with type, title, key, traceId and any extension data, plus a Request-Id header"),
        new("Client", "ExceptionDelegatingHandler", "throws the same exception type again, with its message, Key and data"),
        new("Client", "Your catch, or the component", "reacts to it, or lets OnInitAsync or WrapHandled hand it on"),
        new("Client", "ClientExceptionHandlerBase", "logs it with the app's context and shows it")
    ];

    /// <summary>A handler of the family tree (the handlers' visual): its name, its project, what it handles, and the handlers that derive from it.</summary>
    public static readonly ErrorHandlingHandler[] ClientHandlers =
    [
        new("WebClientExceptionHandler", "Client.Web", "Blazor WebAssembly, in the browser"),
        new("MauiExceptionHandler", "Client.Maui", "the Android, iOS, macOS, Windows and Linux apps"),
        new("WindowsExceptionHandler", "Client.Windows", "the Windows Forms app"),
        new("WebServerExceptionHandler", "Server.Web", "components running on the server: Blazor Server and pre-rendering")
    ];

    public static readonly BoardSource[] Sources =
    [
        new(KnownExceptionFile),
        new("src/Shared/Infrastructure/Exceptions/RestException.cs"),
        new(NotFoundFile),
        new("src/Shared/Infrastructure/Exceptions/AppProblemDetails.cs"),
        new(SharedHandlerFile),
        new(ExceptionExtensionsFile),
        new(KnownExceptionExtensionsFile),
        new(ApiHandlerFile),
        new(EmailConfirmationFile),
        new(IdentityControllerFile),
        new(UserControllerFile),
        //#if (module == "Admin")
        new(CategoryControllerFile),
        //#endif
        new(DelegatingHandlerFile),
        new(ChangePasswordFile),
        new(SignInPanelFile),
        new(SignInPanelCodeFile),
        new(ElevatedAccessFile),
        new(ComponentBaseFile),
        new(ClientHandlerFile),
        new(ErrorBoundaryFile),
        new(WebProgramFile),
        new(WebProgramServicesFile),
        new(WebClientHandlerFile),
        new(MauiHandlerFile),
        new(WindowsHandlerFile),
        new(WebServerHandlerFile),
        new(BelemetryProcessorFile),
        new("RFC 7807, Problem Details for HTTP APIs", "https://www.rfc-editor.org/rfc/rfc7807", "2026-12-05"),
        new("Ask your own question", "https://bitplatform.dev/ask")
    ];
}
