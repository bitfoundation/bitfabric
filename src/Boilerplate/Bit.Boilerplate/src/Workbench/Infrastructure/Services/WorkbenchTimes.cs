using System.Text.Json;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Says how long ago something happened, the way the Progress page shows it: just now, minutes, hours, then the date; and
/// in which time zone whoever views the page reads a time.
/// </summary>
public static class WorkbenchTimes
{
    public static string Ago(DateTimeOffset at, TimeZoneInfo zone, IStringLocalizer<WorkbenchStrings> localizer)
    {
        var elapsed = DateTimeOffset.UtcNow - at;

        if (elapsed < TimeSpan.FromMinutes(1))
            return localizer[nameof(WorkbenchStrings.TimeJustNow)];

        if (elapsed < TimeSpan.FromHours(1))
            return localizer[nameof(WorkbenchStrings.TimeMinutesAgo), (int)elapsed.TotalMinutes];

        if (elapsed < TimeSpan.FromHours(24))
            return localizer[nameof(WorkbenchStrings.TimeHoursAgo), (int)elapsed.TotalHours];

        return Exact(at, zone);
    }

    /// <summary>The date and time a moment has in a time zone.</summary>
    public static string Exact(DateTimeOffset at, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(at, zone).ToString("g", CultureInfo.CurrentUICulture);

    /// <summary>The culture on the Gregorian calendar, which Persian, for one, doesn't default to: the boards' dates are
    /// written on it.</summary>
    public static CultureInfo Gregorian(CultureInfo culture)
    {
        if (culture.Calendar is GregorianCalendar)
            return culture;

        culture = (CultureInfo)culture.Clone();
        culture.DateTimeFormat.Calendar = culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() ?? new GregorianCalendar();

        return culture;
    }

    /// <summary>
    /// The time zone of whoever views the page, as their browser reports it; none while the page is prerendered, or when
    /// the browser names a zone this machine doesn't know.
    /// </summary>
    public static async Task<TimeZoneInfo?> ViewerTimeZone(IJSRuntime jsRuntime, CancellationToken cancellationToken)
    {
        try
        {
            await using var format = await jsRuntime.InvokeAsync<IJSObjectReference?>("Intl.DateTimeFormat", cancellationToken);

            if (format is null)
                return null;

            var options = await format.InvokeAsync<JsonElement>("resolvedOptions", cancellationToken);

            return options.TryGetProperty("timeZone", out var id) && id.GetString() is { Length: > 0 } zoneId && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var zone) ? zone : null;
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or OperationCanceledException or InvalidOperationException)
        {
            return null;
        }
    }
}
