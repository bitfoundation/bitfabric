namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// The Workbench's public link as the review document holds it: asked for at <see cref="Address"/>, the address the user's
/// browser has the Workbench at, and made or stopped by <see cref="Agent"/> with bit share, which opens it only to the
/// email addresses in <see cref="AllowedMail"/>, each after a code Cloudflare emails them.
/// </summary>
public sealed record WorkbenchShareLink(string Id,
                                       WorkbenchShareStatus Status,
                                       string Address,
                                       IReadOnlyList<string> AllowedMail,
                                       string? By,
                                       string? Agent,
                                       string? Url,
                                       string? Error,
                                       long Sequence,
                                       DateTimeOffset RequestedAt,
                                       DateTimeOffset At)
{
    /// <summary>
    /// How long a request waits for an agent to take it. An older one is no agent's to take, as the user may have left and the
    /// address may serve something else by then; the user asks again.
    /// </summary>
    public static readonly TimeSpan RequestFor = TimeSpan.FromMinutes(5);

    /// <summary>Whether it is a request no agent took in time.</summary>
    public bool IsExpired => Status is WorkbenchShareStatus.Requested && DateTimeOffset.UtcNow - RequestedAt > RequestFor;

    /// <summary>Whether it waits for an agent, to be made or to be stopped.</summary>
    public bool IsPending => Status is WorkbenchShareStatus.Requested ? IsExpired is false : Status is WorkbenchShareStatus.Stopping;

    /// <summary>Whether a link is out there or on its way, so a press of Share shows it rather than asking again.</summary>
    public bool IsLive => Status is WorkbenchShareStatus.Requested ? IsExpired is false : Status is WorkbenchShareStatus.Preparing or WorkbenchShareStatus.Ready;

    /// <summary>The addresses as a sentence shows them, each isolated, so <c>*@</c> keeps its place in right-to-left text.</summary>
    public string AllowedMailText => string.Join(", ", AllowedMail.Select(mail => $"⁨{mail}⁩"));
}
