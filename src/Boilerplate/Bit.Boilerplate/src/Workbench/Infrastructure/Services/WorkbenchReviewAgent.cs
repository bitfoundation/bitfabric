using Bit.Bcrdt;
using Microsoft.AspNetCore.WebUtilities;

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// What the coding agent does on the review, over HTTP: read, wait for, answer and track comments, set page statuses
/// and take screenshots. It edits the server's copy of the review document, which syncs to every open browser.
/// </summary>
public sealed partial class WorkbenchReviewAgent
{
    [AutoInject] private IServiceProvider serviceProvider = default!;
    [AutoInject] private WorkbenchReviewSignal signal = default!;
    [AutoInject] private WorkbenchReviewPresence presence = default!;
    [AutoInject] private WorkbenchSnapshots snapshots = default!;
    [AutoInject] private WorkbenchReviewAttachments attachments = default!;
    [AutoInject] private WorkbenchScreenshotService screenshotService = default!;

    private BcrdtDocumentHost Host => serviceProvider.GetRequiredService<BcrdtDocumentHost>();

    public async Task<List<WorkbenchReviewThread>> GetThreads(CancellationToken cancellationToken)
    {
        return await Host.ReadAsync(WorkbenchReviewDocument.Id, document => WorkbenchReviewDocument.ReadThreads(document.GetMap("threads")), cancellationToken);
    }

    public async Task<Dictionary<string, WorkbenchPageReview>> GetPages(CancellationToken cancellationToken)
    {
        return await Host.ReadAsync(WorkbenchReviewDocument.Id, document => WorkbenchReviewDocument.ReadPages(document.GetMap("pages")), cancellationToken);
    }

    /// <summary>
    /// The review as the agent reads it from GET /api/review: the comments (done ones too when asked),
    /// the page statuses, a request about the Workbench's public link that waits for an agent, and the cursor to wait from.
    /// With pages, only the comments on those pages.
    /// </summary>
    public async Task<object> DescribeReview(bool includeDone, IReadOnlySet<string>? onPages, CancellationToken cancellationToken)
    {
        var (threads, pages, share) = await Host.ReadAsync(WorkbenchReviewDocument.Id, document => (WorkbenchReviewDocument.ReadThreads(document.GetMap("threads")),
                                                                                                     WorkbenchReviewDocument.ReadPages(document.GetMap("pages")),
                                                                                                     WorkbenchShareDocument.Read(document.GetMap(WorkbenchShareDocument.MapName))), cancellationToken);

        threads = [.. threads.Where(t => onPages is null || onPages.Contains(t.PageKey))];
        share = FreshShare(share, 0);

        var cursor = threads.Select(t => t.Sequence).Append(share?.Sequence ?? 0).Max();

        return WorkbenchReviewJson.Describe(threads.Where(t => includeDone || t.Status is not WorkbenchReviewStatus.Done), pages, cursor, share);
    }

    /// <summary>
    /// Returns the comments that changed after the cursor, and a request about the Workbench's public link made after it, as
    /// soon as there are any, or none once the timeout passes. One that is done meanwhile comes too, as the reviewer closed it
    /// or wrote to it while the agent worked, but not to an agent that starts from 0. With pages, only the comments on those
    /// pages, so each of several chats hears about its own; the link's request reaches every one of them.
    /// </summary>
    public async Task<(long Cursor, List<WorkbenchReviewThread> Threads, WorkbenchShareLink? Share)> Wait(string agentName, long since, TimeSpan timeout, CancellationToken cancellationToken, IReadOnlySet<string>? onPages = null)
    {
        presence.Listens(agentName, onPages);

        return await signal.WaitFor(async () =>
        {
            var (threads, share) = await Host.ReadAsync(WorkbenchReviewDocument.Id, document => (WorkbenchReviewDocument.ReadThreads(document.GetMap("threads")),
                                                                                                 WorkbenchShareDocument.Read(document.GetMap(WorkbenchShareDocument.MapName))), cancellationToken);
            var fresh = threads.Where(t => t.Sequence > since && (since > 0 || t.Status is not WorkbenchReviewStatus.Done) && (onPages is null || onPages.Contains(t.PageKey))).ToList();
            var freshShare = FreshShare(share, since);

            return (Cursor: fresh.Select(t => t.Sequence).Append(freshShare?.Sequence ?? since).Max(), Threads: fresh, Share: freshShare);
        }, answer => answer.Threads.Count > 0 || answer.Share is not null, timeout, cancellationToken);
    }

    public Task<bool> Reply(string agentName, string threadId, string text, CancellationToken cancellationToken)
    {
        return Edit(agentName, threadId, isAtWork: true, threads => WorkbenchReviewDocument.AddMessage(threads, threadId, fromAgent: true, agentName, text), cancellationToken);
    }

    /// <summary>Sets a comment's status; while it is working, the review shows the agent on that comment.</summary>
    public Task<bool> SetStatus(string agentName, string threadId, WorkbenchReviewStatus status, CancellationToken cancellationToken)
    {
        return Edit(agentName, threadId, isAtWork: status is WorkbenchReviewStatus.Working, threads => WorkbenchReviewDocument.SetStatus(threads, threadId, status, fromAgent: true), cancellationToken);
    }

    public Task<bool> SetTasks(string agentName, string threadId, IEnumerable<WorkbenchReviewTask> tasks, CancellationToken cancellationToken)
    {
        return Edit(agentName, threadId, isAtWork: true, threads => WorkbenchReviewDocument.SetTasks(threads, threadId, tasks), cancellationToken);
    }

    public async Task<bool> SetPageStatus(string agentName, string pageKey, WorkbenchPageStatus status, CancellationToken cancellationToken)
    {
        if (WorkbenchPageCatalog.Find(pageKey) is not { } page)
            return false;

        await Host.EditAsync(WorkbenchReviewDocument.Id, document => WorkbenchReviewDocument.SetPageStatus(document.GetMap("pages"), page.Key, status, agentName), cancellationToken);
        presence.Listens(agentName, new HashSet<string> { page.Key });

        return true;
    }

    /// <summary>Captures the view a comment was left on, with the page state saved with it.</summary>
    public async Task<(byte[] Png, string FileName)?> Screenshot(string threadId, CancellationToken cancellationToken)
    {
        var thread = (await GetThreads(cancellationToken)).FirstOrDefault(t => t.Id == threadId);

        if (thread is null || WorkbenchPageCatalog.Find(thread.PageKey) is not { } page)
            return null;

        var snapshotId = thread.HasState ? snapshots.Add(await attachments.ReadState(thread.Id)) : null;
        var query = thread.Scenario.ToQueryString();

        return await screenshotService.CapturePage(page, snapshotId is null ? query : QueryHelpers.AddQueryString(query, WorkbenchUrls.SnapshotQueryKey, snapshotId), cancellationToken);
    }

    /// <summary>Edits a comment, and shows the agent at work on it or done with it; returns whether the comment was found.</summary>
    private async Task<bool> Edit(string agentName, string threadId, bool isAtWork, Func<Bit.Bcrdt.BcrdtMap, bool> edit, CancellationToken cancellationToken)
    {
        string? pageKey = null;

        await Host.EditAsync(WorkbenchReviewDocument.Id, document =>
        {
            var threads = document.GetMap("threads");

            pageKey = edit(threads) ? WorkbenchReviewDocument.PageOf(threads, threadId) : null;
        }, cancellationToken);

        if (pageKey is null)
            return false;

        presence.Record(new(agentName, new HashSet<string> { pageKey }, isAtWork ? threadId : null, DateTimeOffset.UtcNow));

        return true;
    }
}
