using Boilerplate.Shared.Features.BackgroundJobs;

namespace Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;

/// <summary>How the Background jobs page names a state, an action, a moment and a schedule.</summary>
public sealed class BackgroundJobsText(IStringLocalizer<AppStrings> localizer, TimeZoneService timeZone, TimeProvider timeProvider)
{
    public static readonly BackgroundJobState[] States = Enum.GetValues<BackgroundJobState>();

    public string StateLabel(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => localizer[nameof(AppStrings.BackgroundJobsStateEnqueued)],
        BackgroundJobState.Scheduled => localizer[nameof(AppStrings.BackgroundJobsStateScheduled)],
        BackgroundJobState.Processing => localizer[nameof(AppStrings.BackgroundJobsStateProcessing)],
        BackgroundJobState.Succeeded => localizer[nameof(AppStrings.BackgroundJobsStateSucceeded)],
        BackgroundJobState.Failed => localizer[nameof(AppStrings.BackgroundJobsStateFailed)],
        _ => localizer[nameof(AppStrings.AuditActionDeleted)]
    };

    /// <summary>What the list of a state says it holds, under its name.</summary>
    public string StateDescription(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => localizer[nameof(AppStrings.BackgroundJobsStateEnqueuedDescription)],
        BackgroundJobState.Scheduled => localizer[nameof(AppStrings.BackgroundJobsStateScheduledDescription)],
        BackgroundJobState.Processing => localizer[nameof(AppStrings.BackgroundJobsStateProcessingDescription)],
        BackgroundJobState.Succeeded => localizer[nameof(AppStrings.BackgroundJobsStateSucceededDescription)],
        BackgroundJobState.Failed => localizer[nameof(AppStrings.BackgroundJobsStateFailedDescription)],
        _ => localizer[nameof(AppStrings.BackgroundJobsStateDeletedDescription)]
    };

    /// <summary>Hangfire's own state names, as a job's history and a recurring job's last run carry them.</summary>
    public string StateLabel(string? hangfireState) => Parse(hangfireState) is { } state ? StateLabel(state) : hangfireState switch
    {
        "Awaiting" => localizer[nameof(AppStrings.BackgroundJobsStateAwaiting)],
        null or "" => "",
        _ => hangfireState
    };

    public static BackgroundJobState? Parse(string? hangfireState) => Enum.TryParse<BackgroundJobState>(hangfireState, ignoreCase: true, out var state) ? state : null;

    public static string StateIcon(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => BitIconName.BuildQueue,
        BackgroundJobState.Scheduled => BitIconName.Clock,
        BackgroundJobState.Processing => BitIconName.Sync,
        BackgroundJobState.Succeeded => BitIconName.CompletedSolid,
        BackgroundJobState.Failed => BitIconName.ErrorBadge,
        _ => BitIconName.Delete
    };

    public static string StateIcon(string? hangfireState) => Parse(hangfireState) is { } state ? StateIcon(state) : BitIconName.Clock;

    public static BitColor StateColor(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => BitColor.Info,
        BackgroundJobState.Scheduled => BitColor.Tertiary,
        BackgroundJobState.Processing => BitColor.Primary,
        BackgroundJobState.Succeeded => BitColor.Success,
        BackgroundJobState.Failed => BitColor.Error,
        _ => BitColor.SecondaryForeground
    };

    public static BitColor StateColor(string? hangfireState) => Parse(hangfireState) is { } state ? StateColor(state) : BitColor.SecondaryForeground;

    /// <summary>The CSS variable of a state's color, for what isn't a component: a tile's accent, a chart's line.</summary>
    public static string StateColorVar(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => BitCss.Var.Color.Info.Main,
        BackgroundJobState.Scheduled => BitCss.Var.Color.Tertiary.Main,
        BackgroundJobState.Processing => BitCss.Var.Color.Primary.Main,
        BackgroundJobState.Succeeded => BitCss.Var.Color.Success.Main,
        BackgroundJobState.Failed => BitCss.Var.Color.Error.Main,
        _ => BitCss.Var.Color.Foreground.Secondary.Main
    };

    /// <summary>The recurring jobs' accent: a severe warning's orange, since the secondary color is a fill that some design systems draw too faint for an icon on the page.</summary>
    public static string RecurringColorVar => BitCss.Var.Color.SevereWarning.Main;

    /// <summary>What putting a job of this state back in its queue is called; null where it is already there, or still running.</summary>
    public string? RequeueLabel(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Failed => localizer[nameof(AppStrings.BackgroundJobsRetry)].Value,
        BackgroundJobState.Scheduled => localizer[nameof(AppStrings.BackgroundJobsRunNow)].Value,
        BackgroundJobState.Enqueued or BackgroundJobState.Processing => null,
        _ => localizer[nameof(AppStrings.BackgroundJobsRunAgain)].Value
    };

    /// <summary>A running job is left to finish: the server refuses to delete or requeue it.</summary>
    public static bool CanDelete(BackgroundJobState state) => state is not (BackgroundJobState.Deleted or BackgroundJobState.Processing);

    /// <summary>"Send email" and "EmailServiceJobsRunner" from <c>EmailServiceJobsRunner.SendEmail</c>.</summary>
    public static (string Method, string? Type) SplitName(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return ("?", null);

        var dot = name.LastIndexOf('.');

        return dot < 0 ? (name, null) : (name[(dot + 1)..], name[..dot]);
    }

    public DateTimeOffset Local(DateTimeOffset at) => timeZone.ToLocalTime(at);

    public string Exact(DateTimeOffset at) => Local(at).ToString("ddd d MMM yyyy, HH:mm:ss", CultureInfo.CurrentCulture);

    /// <summary>"3 min ago" or "in 5 min", from now.</summary>
    public string Relative(DateTimeOffset? at)
    {
        if (at is null)
            return "–";

        var span = at.Value - timeProvider.GetUtcNow();
        var future = span > TimeSpan.Zero;
        var length = span.Duration();

        if (length < TimeSpan.FromSeconds(10))
            return localizer[nameof(AppStrings.StatusNoticeJustNow)];

        var amount = length.TotalMinutes < 1 ? localizer[nameof(AppStrings.BackgroundJobsSeconds), (int)length.TotalSeconds]
            : length.TotalHours < 1 ? localizer[nameof(AppStrings.BackgroundJobsMinutes), (int)length.TotalMinutes]
            : length.TotalDays < 1 ? localizer[nameof(AppStrings.BackgroundJobsHours), (int)length.TotalHours]
            : localizer[nameof(AppStrings.BackgroundJobsDays), (int)length.TotalDays];

        return future ? localizer[nameof(AppStrings.BackgroundJobsInFuture), amount] : localizer[nameof(AppStrings.BackgroundJobsAgo), amount];
    }

    public string Duration(TimeSpan? duration)
    {
        if (duration is not { } d)
            return "–";

        return d.TotalSeconds < 1 ? localizer[nameof(AppStrings.BackgroundJobsMilliseconds), (int)d.TotalMilliseconds]
            : d.TotalMinutes < 1 ? localizer[nameof(AppStrings.BackgroundJobsSeconds), d.TotalSeconds.ToString("0.#", CultureInfo.CurrentCulture)]
            : d.TotalHours < 1 ? localizer[nameof(AppStrings.BackgroundJobsMinutesSeconds), (int)d.TotalMinutes, d.Seconds]
            : localizer[nameof(AppStrings.BackgroundJobsHoursMinutes), (int)d.TotalHours, d.Minutes];
    }

    /// <summary>A cron schedule in words for the common shapes Hangfire's <c>Cron</c> helpers write; null for any other.</summary>
    public string? Schedule(string cron)
    {
        var parts = cron.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 5)
            return null;

        var (minute, hour, day, month, weekDay) = (parts[0], parts[1], parts[2], parts[3], parts[4]);

        if (day != "*" || month != "*")
            return null;

        if (hour == "*" && weekDay == "*")
        {
            if (minute == "*")
                return localizer[nameof(AppStrings.BackgroundJobsEveryMinute)];

            if (minute.StartsWith("*/", StringComparison.Ordinal) && int.TryParse(minute[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var everyMinutes))
                return localizer[nameof(AppStrings.BackgroundJobsEveryMinutes), everyMinutes];

            if (int.TryParse(minute, NumberStyles.None, CultureInfo.InvariantCulture, out var atMinute))
                return localizer[nameof(AppStrings.BackgroundJobsEveryHourAtMinute), atMinute];

            return null;
        }

        if (int.TryParse(minute, NumberStyles.None, CultureInfo.InvariantCulture, out var m) is false)
            return null;

        if (hour.StartsWith("*/", StringComparison.Ordinal) && int.TryParse(hour[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var everyHours) && weekDay == "*")
            return localizer[nameof(AppStrings.BackgroundJobsEveryHoursAtMinute), everyHours, m];

        if (int.TryParse(hour, NumberStyles.None, CultureInfo.InvariantCulture, out var h) is false)
            return null;

        var time = new TimeOnly(h, m).ToString("HH:mm", CultureInfo.InvariantCulture);

        if (weekDay == "*")
            return localizer[nameof(AppStrings.BackgroundJobsEveryDayAt), time];

        if (int.TryParse(weekDay, NumberStyles.None, CultureInfo.InvariantCulture, out var dayOfWeek) && dayOfWeek is >= 0 and <= 6)
            return localizer[nameof(AppStrings.BackgroundJobsEveryWeekdayAt), CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)dayOfWeek), time];

        return null;
    }
}
