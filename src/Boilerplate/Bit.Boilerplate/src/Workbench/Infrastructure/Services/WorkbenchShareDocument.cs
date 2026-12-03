using System.Globalization;
using System.Text.RegularExpressions;
using Bit.Bcrdt;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// Reads and writes the Workbench's public link, one at a time, in the review document's share map: the user at this
/// computer asks for it, for the email addresses that may open it, and stops it, and an agent takes the request, makes
/// the link with bit share and stops it. Each of the user's requests raises its sequence, so the agents' waits hear of it.
/// </summary>
public static partial class WorkbenchShareDocument
{
    public const string MapName = "share";

    public const int MaxUrlLength = 500;

    public const int MaxErrorLength = 1000;

    public const int MaxAllowedMail = 20;

    /// <summary>
    /// The addresses written with commas, Persian and Arabic ones too, spaces or new lines between them, each a whole address or <c>*@</c> and a domain,
    /// as bit share's --allowed-mail takes them; null when there is none, too many or one that isn't an address.
    /// </summary>
    public static IReadOnlyList<string>? ParseAllowedMail(string? text)
    {
        var entries = (text ?? string.Empty).Split([',', '\u060C', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
                                            .Select(entry => entry.ToLowerInvariant())
                                            .Distinct()
                                            .ToList();

        return entries.Count is > 0 and <= MaxAllowedMail && entries.All(entry => entry.Length <= 254 && AllowedMailPattern().IsMatch(entry)) ? entries : null;
    }

    // The same as bit share's, so an address the dialog takes is one it takes too.
    [GeneratedRegex(@"^(\*|[^@\s,*]+)@[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$")]
    private static partial Regex AllowedMailPattern();

    public static WorkbenchShareLink? Read(BcrdtMap share)
    {
        if (share.Get("id") is not string { Length: > 0 } id || Enum.TryParse<WorkbenchShareStatus>(share.Get("status") as string, ignoreCase: true, out var status) is false)
            return null;

        return new(id,
                   status,
                   share.Get("address") as string ?? string.Empty,
                   (share.Get("allowedMail") as string)?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [],
                   share.Get("by") as string,
                   share.Get("agent") as string,
                   share.Get("url") as string,
                   share.Get("error") as string,
                   share.Get("seq") is { } seq ? Convert.ToInt64(seq, CultureInfo.InvariantCulture) : 0,
                   ReadTime(share, "requestedAt") ?? DateTimeOffset.MinValue,
                   ReadTime(share, "at") ?? DateTimeOffset.MinValue);
    }

    /// <summary>
    /// Asks for a link to the Workbench at the address, which opens only to the allowed addresses, in place of one that failed
    /// or a request no agent took in time; false while a link is live or being stopped, which another window may have asked
    /// for since this one last read it.
    /// </summary>
    public static bool Request(BcrdtMap share, string id, string address, IReadOnlyList<string> allowedMail, string by)
    {
        if (Read(share) is { IsLive: true } or { Status: WorkbenchShareStatus.Stopping })
            return false;

        Clear(share);

        var now = Now();

        share.Set("id", id);
        share.Set("status", nameof(WorkbenchShareStatus.Requested));
        share.Set("address", address);
        share.Set("allowedMail", string.Join(',', allowedMail.Take(MaxAllowedMail)));
        share.Set("by", Trim(by, WorkbenchReviewDocument.MaxNameLength));
        share.Set("seq", WorkbenchReviewDocument.NextSequence());
        share.Set("requestedAt", now);
        share.Set("at", now);

        return true;
    }

    /// <summary>
    /// An agent takes the request before it starts bit share; false when it isn't the current one, another agent took it, or
    /// it waited too long.
    /// </summary>
    public static bool Claim(BcrdtMap share, string id, string agent)
    {
        if (Read(share) is not { Status: WorkbenchShareStatus.Requested, IsExpired: false } link || link.Id != id)
            return false;

        share.Set("status", nameof(WorkbenchShareStatus.Preparing));
        share.Set("agent", Trim(agent, WorkbenchReviewDocument.MaxNameLength));
        share.Set("at", Now());

        return true;
    }

    /// <summary>
    /// The agent that took the request sends the link, or what went wrong; false when it isn't the current request, another
    /// agent took it, or it isn't being prepared any more, as when the user stopped it meanwhile.
    /// </summary>
    public static bool Complete(BcrdtMap share, string id, string agent, string? url, string? error)
    {
        if (Read(share) is not { Status: WorkbenchShareStatus.Preparing } link || link.Id != id || link.Agent != Trim(agent, WorkbenchReviewDocument.MaxNameLength))
            return false;

        share.Set("status", (url is null ? WorkbenchShareStatus.Failed : WorkbenchShareStatus.Ready).ToString());
        share.Set("url", Trim(url, MaxUrlLength));
        share.Set("error", url is null ? Trim(error, MaxErrorLength) : null);
        share.Set("at", Now());

        return true;
    }

    /// <summary>
    /// The user stops the link: a request no agent took yet, or one that failed, is dropped, and the agent that took one is
    /// asked to stop its bit share.
    /// </summary>
    public static bool Stop(BcrdtMap share)
    {
        switch (Read(share)?.Status)
        {
            case WorkbenchShareStatus.Requested or WorkbenchShareStatus.Failed:
                Clear(share);
                return true;
            case WorkbenchShareStatus.Preparing or WorkbenchShareStatus.Ready:
                share.Set("status", nameof(WorkbenchShareStatus.Stopping));
                share.Set("seq", WorkbenchReviewDocument.NextSequence());
                share.Set("at", Now());
                return true;
            default:
                return false;
        }
    }

    /// <summary>The agent says the link's bit share has stopped; false when the id isn't the current link's.</summary>
    public static bool Remove(BcrdtMap share, string id)
    {
        if (Read(share)?.Id != id)
            return false;

        Clear(share);

        return true;
    }

    private static void Clear(BcrdtMap share)
    {
        foreach (var key in share.Keys.ToArray())
        {
            share.Delete(key);
        }
    }

    private static string Now() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

    private static string? Trim(string? value, int length) => value?.Trim() is { } trimmed && trimmed.Length > length ? trimmed[..length] : value?.Trim();

    private static DateTimeOffset? ReadTime(BcrdtMap map, string key) => DateTimeOffset.TryParse(map.Get(key) as string, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;
}
