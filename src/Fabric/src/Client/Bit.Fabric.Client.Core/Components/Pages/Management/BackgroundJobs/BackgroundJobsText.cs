using Bit.Fabric.Shared.Features.BackgroundJobs;

namespace Bit.Fabric.Client.Core.Components.Pages.Management.BackgroundJobs;

/// <summary>How the Background jobs page names a state, an action, a moment and a schedule.</summary>
public sealed class BackgroundJobsText(IStringLocalizer<AppStrings> localizer, TimeZoneService timeZone, TimeProvider timeProvider)
{
    public static readonly BackgroundJobState[] States = Enum.GetValues<BackgroundJobState>();

    public string StateLabel(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => localizer["Enqueued"],
        BackgroundJobState.Scheduled => localizer["Scheduled"],
        BackgroundJobState.Processing => localizer["Processing"],
        BackgroundJobState.Succeeded => localizer["Succeeded"],
        BackgroundJobState.Failed => localizer["Failed"],
        _ => localizer["Deleted"]
    };

    /// <summary>What the list of a state says it holds, under its name.</summary>
    public string StateDescription(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Enqueued => localizer["Waiting in their queues for a free worker."],
        BackgroundJobState.Scheduled => localizer["Waiting for their time, such as a failed job's next try."],
        BackgroundJobState.Processing => localizer["Running on a server right now."],
        BackgroundJobState.Succeeded => localizer["Finished. Hangfire keeps them for a while, then deletes them."],
        BackgroundJobState.Failed => localizer["Out of tries. They stay here until you retry or delete them."],
        _ => localizer["Deleted by someone or by Hangfire. Kept for a while, then gone."]
    };

    /// <summary>Hangfire's own state names, as a job's history and a recurring job's last run carry them.</summary>
    public string StateLabel(string? hangfireState) => Parse(hangfireState) is { } state ? StateLabel(state) : hangfireState switch
    {
        "Awaiting" => localizer["Awaiting"],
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

    /// <summary>What putting a job of this state back in its queue is called; null where it is already there.</summary>
    public string? RequeueLabel(BackgroundJobState state) => state switch
    {
        BackgroundJobState.Failed => localizer["Retry"],
        BackgroundJobState.Scheduled => localizer["Run now"],
        BackgroundJobState.Enqueued => null,
        _ => localizer["Run again"]
    };

    public static bool CanDelete(BackgroundJobState state) => state is not BackgroundJobState.Deleted;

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
            return localizer["just now"];

        var amount = length.TotalMinutes < 1 ? localizer["{0} s", (int)length.TotalSeconds]
            : length.TotalHours < 1 ? localizer["{0} min", (int)length.TotalMinutes]
            : length.TotalDays < 1 ? localizer["{0} h", (int)length.TotalHours]
            : localizer["{0} d", (int)length.TotalDays];

        return future ? localizer["in {0}", amount] : localizer["{0} ago", amount];
    }

    public string Duration(TimeSpan? duration)
    {
        if (duration is not { } d)
            return "–";

        return d.TotalSeconds < 1 ? localizer["{0} ms", (int)d.TotalMilliseconds]
            : d.TotalMinutes < 1 ? localizer["{0} s", d.TotalSeconds.ToString("0.#", CultureInfo.CurrentCulture)]
            : d.TotalHours < 1 ? localizer["{0} min {1} s", (int)d.TotalMinutes, d.Seconds]
            : localizer["{0} h {1} min", (int)d.TotalHours, d.Minutes];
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
                return localizer["Every minute"];

            if (minute.StartsWith("*/", StringComparison.Ordinal) && int.TryParse(minute[2..], out var everyMinutes))
                return localizer["Every {0} minutes", everyMinutes];

            if (int.TryParse(minute, out var atMinute))
                return localizer["Every hour, at minute {0}", atMinute];

            return null;
        }

        if (int.TryParse(minute, out var m) is false)
            return null;

        if (hour.StartsWith("*/", StringComparison.Ordinal) && int.TryParse(hour[2..], out var everyHours) && weekDay == "*")
            return localizer["Every {0} hours, at minute {1}", everyHours, m];

        if (int.TryParse(hour, out var h) is false)
            return null;

        var time = new TimeOnly(h, m).ToString("HH:mm", CultureInfo.InvariantCulture);

        if (weekDay == "*")
            return localizer["Every day at {0}", time];

        if (int.TryParse(weekDay, out var dayOfWeek) && dayOfWeek is >= 0 and <= 6)
            return localizer["Every {0} at {1}", CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)dayOfWeek), time];

        return null;
    }
}
