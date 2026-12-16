using System.Text.Json;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.Audit;

/// <summary>
/// The activity log's rows by the user and about their account. Erasure keeps the rows, which record what others did too,
/// and empties what is the user's: the device and IP of the rows they wrote, and the name and values of the rows about them.
/// </summary>
public partial class AuditEntriesPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;

    public string Key => "activity";

    public int Order => 35;

    public string Purpose => "A record of who changed what in the application, and when: your own changes, your sign-ins and security events, and what others did to your account. You see it under Settings › Activity.";

    public string Retention => $"{serverApiSettings.AuditRetention.TotalDays:0} days, then deleted by a daily job. Deleting your account keeps the rows, without your device, IP address, name or the values that were yours.";

    public PersonalDataErasure Erasure => PersonalDataErasure.ErasureService;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.AuditEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId || e.AboutUserId == userId)
            .OrderBy(e => e.At)
            .ToArrayAsync(cancellationToken);

        var export = rows.Select(e => new
        {
            e.At,
            ByYou = e.UserId == userId,
            e.Action,
            e.ItemType,
            e.ItemTitle,
            e.Changes,
            // Another person's device and IP are theirs, so only those of your own rows and of failed sign-ins on your account.
            Device = e.UserId == userId || e.UserId == null ? e.Device : null,
            Ip = e.UserId == userId || e.UserId == null ? e.Ip : null
        });

        return JsonSerializer.SerializeToNode(export, IPersonalDataSource.SerializerOptions);
    }

    public async Task Erase(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        await dbContext.AuditEntries
            .Where(e => e.UserId == context.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Device, (string?)null).SetProperty(e => e.Ip, (string?)null), cancellationToken);

        await dbContext.AuditEntries
            .Where(e => e.AboutUserId == context.UserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.ItemTitle, (string?)null).SetProperty(e => e.Changes, new List<AuditChangeDto>()), cancellationToken);
    }
}
