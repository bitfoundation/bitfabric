//+:cnd:noEmit
using FluentStorage.Storage;
using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Server.Api.Features.Attachments;

/// <summary>Deletes the uploads nothing needs any more, with their files.</summary>
public partial class AttachmentsRetentionJobRunner
{
    public const string RecurringJobId = nameof(AttachmentsRetentionJobRunner);

    //#if (module == "Sales" || module == "Admin")
    /// <summary>How long a product form may stay open between a picture's upload and the save that takes it.</summary>
    private static readonly TimeSpan unusedProductImagesRetention = TimeSpan.FromDays(1);

    //#endif
    /// <summary>Bounds the work of one run; the job is hourly, so a backlog drains over successive runs.</summary>
    private const int MaxDeletionsPerRun = 100;

    [AutoInject] private IStore blobStorage = default!;
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    //#if (signalR == true)
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    //#endif
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private ILogger<AttachmentsRetentionJobRunner> logger = default!;

    public async Task EnforceRetention(CancellationToken cancellationToken)
    {
        //#if (signalR == true)
        var retention = serverApiSettings.AiChatImagesRetention;

        // Zero would expire every picture on upload; a misconfiguration, not a policy.
        if (retention <= TimeSpan.Zero)
            throw new InvalidOperationException($"{nameof(ServerApiSettings.AiChatImagesRetention)} must be greater than zero.");

        var aiChatImagesExpiredBefore = timeProvider.GetUtcNow() - retention;

        await Delete(dbContext.Attachments.Where(att => att.Kind == AttachmentKind.AiChatImage && att.CreatedOn < aiChatImagesExpiredBefore), cancellationToken);
        //#endif

        //#if (module == "Sales" || module == "Admin")
        // Those of a form that was never saved, those a form removed and those of a deleted product.
        var unusedBefore = timeProvider.GetUtcNow() - unusedProductImagesRetention;

        await Delete(dbContext.Attachments
            //#if (multitenant == true)
            // The pictures of every tenant's products are in use.
            .IgnoreQueryFilters()
            //#endif
            .Where(att => (att.Kind == AttachmentKind.ProductImageMedium || att.Kind == AttachmentKind.ProductImageLarge || att.Kind == AttachmentKind.ProductImageOriginal)
                && att.CreatedOn < unusedBefore
                && dbContext.ProductImages.Any(image => image.Id == att.Id) == false), cancellationToken);
        //#endif
    }

    private async Task Delete(IQueryable<Attachment> expired, CancellationToken cancellationToken)
    {
        var expiredAttachments = await expired
            .OrderBy(att => att.CreatedOn)
            .Take(MaxDeletionsPerRun)
            .AsNoTracking()
            .ToArrayAsync(cancellationToken);

        List<Guid> deletedIds = [];

        foreach (var attachment in expiredAttachments)
        {
            // Blob first, row second - the opposite order to UserErasureService, because here the row exists ONLY to
            // say where the blob is, so dropping it first strands a file nothing can name again.
            try
            {
                if (attachment.Path is not null && await blobStorage.ObjectExists(attachment.Path, cancellationToken))
                {
                    await blobStorage.DeleteSingleObject(attachment.Path, cancellationToken);
                }
            }
            catch (Exception exp)
            {
                // The row is kept on purpose: the pointer is what lets the next run retry. Dropping it would turn a
                // transient storage failure into a file kept forever.
                logger.LogError(exp, "Could not delete the expired attachment at {BlobPath}; its row is kept so the next run retries it.", attachment.Path);
                continue;
            }

            // Reached for an already-missing blob too, which is what makes the pass idempotent. ExecuteDelete rather than
            // a tracked remove: another worker may have deleted the row, which would fail the whole run on a concurrency check.
            await dbContext.Attachments.Where(att => att.Id == attachment.Id && att.Kind == attachment.Kind).ExecuteDeleteAsync(cancellationToken);

            deletedIds.Add(attachment.Id);
        }

        if (deletedIds.Count is 0)
            return;

        logger.LogInformation("Deleted {DeletedCount} expired attachment(s).", deletedIds.Count);

        await responseCacheService.PurgeAttachmentCache([.. deletedIds]);
    }
}
