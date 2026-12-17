using System.Net;
using Hangfire.Common;
using Hangfire.Storage;

namespace Boilerplate.Server.Api.Features.BackgroundJobs;

/// <summary>How a Hangfire job's name, arguments and times are written for people: the Background jobs page's and Dev MCP's.</summary>
public static class HangfireText
{
    private static readonly JsonSerializerOptions argumentOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary><c>EmailServiceJobsRunner.SendEmailJob</c>, from the job or, when its type no longer loads, from what was stored.</summary>
    public static string? NameOf(Job? job, InvocationData? invocationData)
    {
        if (job is not null)
            return $"{job.Type.Name}.{job.Method.Name}";

        if (invocationData?.Type is not { Length: > 0 } type)
            return null;

        var typeName = type.Split(',')[0];

        return $"{typeName[(typeName.LastIndexOf('.') + 1)..]}.{invocationData.Method}";
    }

    public static string FormatArgument(object? argument)
    {
        if (argument is null)
            return "null";
        if (argument is string text)
            return WebUtility.HtmlDecode(text);
        if (argument is CancellationToken)
            return "<CancellationToken>";
        if (argument.GetType().Name is "PerformContext")
            return "<PerformContext>";
        try
        {
            return JsonSerializer.Serialize(argument, argument.GetType(), argumentOptions);
        }
        catch
        {
            return argument.ToString() ?? argument.GetType().Name;
        }
    }

    /// <summary>
    /// Hangfire keeps every timestamp in UTC, but storages disagree on the kind they hand it back with: EF Core's (SQLite)
    /// says Unspecified, which an implicit conversion to <see cref="DateTimeOffset"/> would read as local time.
    /// </summary>
    public static DateTimeOffset? Utc(DateTime? at) => at is null ? null : new DateTimeOffset(at.Value.Ticks, TimeSpan.Zero);
}
