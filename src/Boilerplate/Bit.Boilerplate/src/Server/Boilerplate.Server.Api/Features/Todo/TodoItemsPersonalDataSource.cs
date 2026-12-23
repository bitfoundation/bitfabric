//+:cnd:noEmit
using System.Text.Json;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.Todo;

/// <summary>
/// Content the user wrote. The only section of the export whose rows are not about the account but authored through it.
/// </summary>
public partial class TodoItemsPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;
    //#if (offlineDb == true)
    [AutoInject] private Bit.Bsync.IBsyncBlobStore filesStore = default!;
    //#endif

    public string Key => "todoItems";

    public int Order => 60;

    public string Purpose => "Storing the to-do items you create, and syncing them to your devices.";

    public string Retention => "For as long as the account exists.";

    public PersonalDataErasure Erasure => PersonalDataErasure.CascadeFromUser;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var todoItems = await dbContext.TodoItems
            .AsNoTracking()
            .Where(todoItem => todoItem.UserId == userId)
            .OrderBy(todoItem => todoItem.UpdatedAt)
            .Select(todoItem => new
            {
                todoItem.Id,
                todoItem.Title,
                todoItem.IsDone,
                todoItem.UpdatedAt,
                //#if (offlineDb == true)
                Photos = todoItem.Photos.Select(photo => new { photo.FileName, photo.ContentType, photo.Size, File = photo.Id + Path.GetExtension(photo.FileName) }),
                //#endif
            })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(todoItems, IPersonalDataSource.SerializerOptions);
    }

    //#if (offlineDb == true)
    public async Task<PersonalDataFile[]> ExportFiles(Guid userId, CancellationToken cancellationToken)
    {
        var photos = await dbContext.TodoItemPhotos
            .Where(photo => photo.TodoItem!.UserId == userId)
            .Select(photo => new { photo.Id, photo.Sha256, photo.FileName })
            .ToArrayAsync(cancellationToken);

        List<PersonalDataFile> files = [];

        foreach (var photo in photos)
        {
            if (await filesStore.ExistsAsync(photo.Sha256, cancellationToken) is false)
                continue;

            files.Add(new(photo.Id + Path.GetExtension(photo.FileName), async ct => (await filesStore.OpenReadAsync(photo.Sha256, ct))!));
        }

        return [.. files];
    }
    //#endif
}
