using System.Collections.Concurrent;

namespace Boilerplate.LandingPage.Server.Features.Waitlist;

public sealed record WaitlistEntry
{
    public required string Site { get; init; }

    public required string Email { get; init; }

    public string[] Platforms { get; init; } = [];

    public bool WantsUpdates { get; init; }

    public required string Culture { get; init; }

    public string? Source { get; init; }

    public string? Medium { get; init; }

    public string? Campaign { get; init; }

    public string? Referrer { get; init; }

    public required string Token { get; init; }

    public DateTimeOffset JoinedOn { get; init; }

    public DateTimeOffset? ConfirmationSentOn { get; init; }

    public int ConfirmationsSent { get; init; }

    public DateTimeOffset? ConfirmedOn { get; init; }

    public DateTimeOffset? AnnouncedOn { get; init; }
}

public interface IWaitlistStore
{
    /// <summary>Adds the entry, or gives back the one the list already has for its site and email.</summary>
    Task<WaitlistEntry> AddAsync(WaitlistEntry entry, CancellationToken cancellationToken);

    Task<WaitlistEntry?> FindByTokenAsync(string token, CancellationToken cancellationToken);

    Task UpdateAsync(WaitlistEntry entry, CancellationToken cancellationToken);

    Task RemoveAsync(WaitlistEntry entry, CancellationToken cancellationToken);
}

// The waitlist is kept in memory, so it is gone on every restart. Keep it wherever suits you instead: a table in
// your database, an endpoint of your API server, or your mailing list service. Implement IWaitlistStore and register it.
public sealed class InMemoryWaitlistStore : IWaitlistStore
{
    private readonly ConcurrentDictionary<string, WaitlistEntry> entries = new(StringComparer.OrdinalIgnoreCase);

    public Task<WaitlistEntry> AddAsync(WaitlistEntry entry, CancellationToken cancellationToken)
    {
        return Task.FromResult(entries.GetOrAdd($"{entry.Site}:{entry.Email}", entry));
    }

    public Task<WaitlistEntry?> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        return Task.FromResult(entries.Values.FirstOrDefault(e => e.Token == token));
    }

    public Task UpdateAsync(WaitlistEntry entry, CancellationToken cancellationToken)
    {
        entries[$"{entry.Site}:{entry.Email}"] = entry;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(WaitlistEntry entry, CancellationToken cancellationToken)
    {
        entries.TryRemove($"{entry.Site}:{entry.Email}", out _);
        return Task.CompletedTask;
    }
}
