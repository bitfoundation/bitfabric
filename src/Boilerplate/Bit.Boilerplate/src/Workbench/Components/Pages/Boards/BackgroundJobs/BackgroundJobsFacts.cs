//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BackgroundJobs;

/// <summary>One of the three ways the project ends work the user started (the map's visual): what it is, when, and an example.</summary>
public sealed record BackgroundJobsFate(string IconName, string Name, string Tool, string When, string Example);

/// <summary>A run of a job on the retry timeline: when it starts after the first, and what happens if it fails.</summary>
public sealed record BackgroundJobsRun(string Label, string At, string Outcome, bool IsLast = false);

/// <summary>
/// What the cancellation and background jobs board shows, read from the code it points at. A project with the Todo sample
/// sees its Todo controller and page, the guide's own example; any other project sees the same ideas on the user's
/// sessions, which every project has. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class BackgroundJobsFacts
{
    public const string AppComponentBaseFile = "src/Client/Boilerplate.Client.Core/Components/AppComponentBase.cs";
    public const string SignOutDialogFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Header/SignOutConfirmDialog.razor";
    public const string PhoneServiceFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/PhoneService.cs";
    public const string PhoneJobsRunnerFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/PhoneServiceJobsRunner.cs";
    public const string ProgramServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string ProgramMiddlewaresFile = "src/Server/Boilerplate.Server.Api/Program.Middlewares.cs";
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";

    public static readonly GuideExcerpt CurrentToken = new(AppComponentBaseFile, """
        private CancellationTokenSource? cts = new();

        protected CancellationToken CurrentCancellationToken
        {
            get
            {
                if (cts == null)
                    throw new OperationCanceledException("Component already disposed.");
                cts.Token.ThrowIfCancellationRequested();
                return cts.Token;
            }
        }

        public async ValueTask DisposeAsync()
        {
            // ...
            using var currentCts = cts;
            cts = null;
            var cancellation = currentCts?.TryCancel() ?? Task.CompletedTask;
            // ...
        }
        """, [1, 3, 17, 18, 19]);

    public static readonly GuideExcerpt SignOutLock = new(SignOutDialogFile, """
        @if (IsOpen)
        {
            <!-- Close this dialog when navigation occurs (click on the back button) instead of navigating away from the current page -->
            <NavigationLock OnBeforeInternalNavigation="HandleNavigation" />
        }
        """, [4]);

    public static readonly GuideExcerpt SignOutCode = new(SignOutDialogFile + ".cs", """
        private bool isSigningOut;

        private async Task SignOut()
        {
            if (isSigningOut) return;

            try
            {
                isSigningOut = true;

                await AuthManager.SignOut(CurrentCancellationToken);
            }
            finally
            {
                isSigningOut = false;
            }

            await CloseModal();
        }

        private async Task HandleNavigation(LocationChangingContext context)
        {
            context.PreventNavigation();

            if (isSigningOut) return;

            IsOpen = false;
            await IsOpenChanged.InvokeAsync(false);
        }
        """, [5, 9, 15, 23, 25]);

    public static readonly GuideExcerpt Enqueue = new(PhoneServiceFile, """
        [AutoInject] private readonly IBackgroundJobClient backgroundJobClient = default!;

        public virtual async Task SendSms(string messageText, string phoneNumber)
        {
            if (hostEnvironment.IsDevelopment())
            {
                LogSendSms(phoneLogger, messageText, phoneNumber);
            }

            if (appSettings.Sms?.Configured is not true) return;

            backgroundJobClient.Enqueue<PhoneServiceJobsRunner>(x => x.SendSms(phoneNumber, messageText));
        }
        """, [1, 12]);

    public static readonly GuideExcerpt Runner = new(PhoneJobsRunnerFile, """
        public partial class PhoneServiceJobsRunner
        {
            [AutoInject] private ISmsClient smsClient = default!;
            [AutoInject] private ApiServerExceptionHandler serverExceptionHandler = default!;

            [AutomaticRetry(Attempts = 3, DelaysInSeconds = [30],
                            OnAttemptsExceeded = AttemptsExceededAction.Delete)]
            public async Task SendSms(string phoneNumber, string messageText,
                PerformContext context = null!,
                CancellationToken cancellationToken = default)
            {
                SmsSendResult? result = null;
                try
                {
                    result = await smsClient.SendAsync(new() { To = phoneNumber, Body = messageText }, cancellationToken);

                    if (result.Success is false)
                        throw new InvalidOperationException(result.ErrorMessage).WithData(/* provider, code, IsTransient */);
                }
                catch (Exception exp)
                {
                    serverExceptionHandler.Handle(exp, new()
                    {
                        { "PhoneNumber", phoneNumber },
                        { "JobId", context.BackgroundJob.Id }
                    });
                    if (cancellationToken.IsCancellationRequested || (exp is not KnownException && result?.IsTransientFailure is not false))
                        throw; // To retry the job
                }
            }
        }
        """, [6, 7, 9, 10, 27, 28]);

    public static readonly GuideExcerpt Registration = new(ProgramServicesFile, """
        services.AddScoped<EmailServiceJobsRunner>();
        services.AddScoped<PhoneService>();
        services.AddScoped<PhoneServiceJobsRunner>();
        """, [3]);

    public static readonly GuideExcerpt Recurring = new(ProgramMiddlewaresFile, """
        recurringJobManager.AddOrUpdate<UserSessionsRetentionJobRunner>(UserSessionsRetentionJobRunner.RecurringJobId,
                                                                       runner => runner.EnforceRetention(CancellationToken.None),
                                                                       Cron.Daily);
        scheduled.Add(UserSessionsRetentionJobRunner.RecurringJobId);
        // ... the other retention jobs ...

        app.RemoveUnscheduledRecurringJobs(scheduled);
        """, [1, 2, 3, 7]);

    public static readonly GuideExcerpt HangfireSettings = new(AppSettingsFile, """
        "Hangfire": {
            "UseIsolatedStorage": false,
            "UseIsolatedStorage_Comment": "Useful for testing or in production when managing multiple codebases with a single database.",
            "JobExpiration": "1.00:00:00",
            "JobExpiration_Comment": "How long a finished job and its arguments are kept. Quoted in the privacy notice, so change both together."
        },
        """, [2, 4]);

    //#if (redis == true)
    public const string Storage = "Jobs are stored in Redis, on the `redis-persistent` connection (its database 1, keys starting `Boilerplate:Hangfire:`), the persistent Redis the project also uses for distributed locks.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Storage = "Jobs are stored in the app's own database, in the `jobs` schema: Hangfire's tables are part of `AppDbContext`'s model (`OnHangfireModelCreating`), so the migrations create them.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    //#if (sample == true && offlineDb != true)
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Todo/TodoItemController.cs";
    public const string ClientInterfaceFile = "src/Shared/Features/Todo/ITodoItemController.cs";
    public const string PageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/TodoPage.razor.cs";

    public static readonly GuideExcerpt Writes = new(ControllerFile, """
        [HttpPost]
        public async Task<TodoItemDto> Create(TodoItemDto dto, CancellationToken cancellationToken)
        {
            var entityToAdd = dto.Map();
            entityToAdd.UserId = User.GetUserId();
            entityToAdd.UpdatedAt = TimeProvider.GetUtcNow();

            await DbContext.TodoItems.AddAsync(entityToAdd, cancellationToken);
            await DbContext.SaveChangesAsync(cancellationToken);

            return entityToAdd.Map();
        }

        [HttpPut]
        public async Task<TodoItemDto> Update(TodoItemDto dto, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            var entityToUpdate = await DbContext.TodoItems.FirstOrDefaultAsync(t => t.Id == dto.Id && t.UserId == userId, cancellationToken)
                ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);

            dto.Patch(entityToUpdate);

            await DbContext.SaveChangesAsync(cancellationToken);

            return entityToUpdate.Map();
        }

        [HttpDelete("{id}")]
        public async Task Delete(string id, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            // The UserId term is what scopes the delete to the caller; one round trip.
            if (await DbContext.TodoItems
                .Where(t => t.Id == id && t.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken) == 0)
            {
                throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);
            }
        }
        """, [2, 7, 8, 15, 18, 23, 28, 35, 36]);

    public const string WritesNote = "Every async call - `AddAsync`, `SaveChangesAsync`, `FirstOrDefaultAsync`, `ExecuteDeleteAsync` - gets the token, so EF Core can stop the database's work too when the user abandons the request.";

    public const string OwnerTerm = "Note the `t.UserId == userId` term in `Update` and `Delete`. A todo item belongs to one user, so every write is scoped to the caller as well as to the id; without it, any signed-in user holding the feature's policy could change another user's row just by sending its id. Copy that shape, not only the token, in your own per-user controllers.";

    public static readonly GuideExcerpt Query = new(ControllerFile, """
        [HttpGet, EnableQuery]
        public IQueryable<TodoItemDto> Get()
        {
            var userId = User.GetUserId();

            return DbContext.TodoItems
                .Where(t => t.UserId == userId)
                .Project();
        }
        """, [2]);

    public static readonly GuideExcerpt ClientInterface = new(ClientInterfaceFile, """
        [HttpGet]
        Task<List<TodoItemDto>> Get(CancellationToken cancellationToken) => default!;
        """, [2]);

    public static readonly GuideExcerpt ClientCalls = new(PageFile, """
        allTodoItems = await todoItemController.Get(CurrentCancellationToken);

        var addedTodoItem = await todoItemController.Create(new()
        {
            Id = Guid.CreateVersion7().ToString(),
            Title = newTodoTitle
        }, CurrentCancellationToken);

        await todoItemController.Delete(deletingTodoItem.Id, CurrentCancellationToken);

        (await todoItemController.Update(todoItem, CurrentCancellationToken)).Patch(todoItem);
        """, [1, 7, 9, 11]);

    public const string AbandonExample = "Say the user edits a todo item, taps Save, and right away";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string ClientInterfaceFile = "src/Shared/Features/Identity/IUserController.cs";
    public const string PageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/SessionsSection.razor.cs";

    public static readonly GuideExcerpt Writes = new(ControllerFile, """
        [HttpPost("{id}"), Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        public async Task RevokeSession(Guid id, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            var currentSessionId = User.GetSessionId();

            if (id == currentSessionId)
                throw new BadRequestException(); // "Call SignOut instead"

            var userSession = await DbContext.UserSessions
                .FirstOrDefaultAsync(us => us.Id == id && us.UserId == userId, cancellationToken) ?? throw new ResourceNotFoundException().WithData("Reason", "User session not found.");

            DbContext.UserSessions.Remove(userSession);
            await DbContext.SaveChangesAsync(cancellationToken);
            // ...
        }
        """, [2, 12, 15]);

    public const string WritesNote = "Every async call - `FirstOrDefaultAsync`, `SaveChangesAsync` - gets the token, so EF Core can stop the database's work too when the user abandons the request.";

    public const string OwnerTerm = "Note the `us.UserId == userId` term. A session belongs to one user, so the write is scoped to the caller as well as to the id; without it, any signed-in user could revoke another user's session just by sending its id. Copy that shape, not only the token, in your own per-user controllers.";

    public static readonly GuideExcerpt Query = new(ControllerFile, """
        [HttpGet, EnableQuery]
        public IQueryable<UserSessionDto> GetUserSessions()
        {
            var userId = User.GetUserId();

            return DbContext.UserSessions
                .Where(us => us.UserId == userId)
                .Project()
                .OrderByDescending(us => us.RenewedOn);
        }
        """, [2]);

    public static readonly GuideExcerpt ClientInterface = new(ClientInterfaceFile, """
        [HttpGet]
        Task<List<UserSessionDto>> GetUserSessions(CancellationToken cancellationToken) => default!;
        """, [2]);

    public static readonly GuideExcerpt ClientCalls = new(PageFile, """
        var userSessions = await userController.GetUserSessions(CurrentCancellationToken);

        // ...

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            await userController.RevokeSession(session.Id, CurrentCancellationToken);
            // ...
        }
        """, [1, 5, 7]);

    public const string AbandonExample = "Say the user revokes one of their sessions in Settings, and right away";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BackgroundJobsFate[] Fates =
    [
        new(BitIconName.Cancel, "Let it cancel", "CancellationToken", "The user no longer needs the answer", "loading a list, a save they walked away from"),
        new(BitIconName.Lock, "Hold the user", "NavigationLock", "Short work that must finish", "signing out"),
        new(BitIconName.RecurringTask, "Hand it off", "Hangfire job", "Long work, or work that must survive a restart", "texting a code, a PDF report")
    ];

    public static readonly BackgroundJobsRun[] Runs =
    [
        new("Run", "0:00", "fails"),
        new("Retry 1", "0:30", "fails"),
        new("Retry 2", "1:00", "fails"),
        new("Retry 3", "1:30", "fails: deleted", IsLast: true)
    ];

    public static readonly BoardSource[] Sources =
    [
        new(ControllerFile),
        new(ClientInterfaceFile),
        new(PageFile),
        new(AppComponentBaseFile),
        new(SignOutDialogFile),
        new(PhoneServiceFile),
        new(PhoneJobsRunnerFile),
        new(ProgramServicesFile),
        new(ProgramMiddlewaresFile),
        new(AppSettingsFile),
        new("Hangfire's source", "https://github.com/HangfireIO/Hangfire")
    ];
}
