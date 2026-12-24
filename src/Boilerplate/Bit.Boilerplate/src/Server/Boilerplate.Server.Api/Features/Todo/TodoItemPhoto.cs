namespace Boilerplate.Server.Api.Features.Todo;

/// <summary>
/// A photo attached to a to-do item. Its bytes are the user's <see cref="OfflineSync.SyncedFile"/> with the same <see cref="Sha256"/>.
/// </summary>
[Index(nameof(Sha256))]
[PrimaryKey(nameof(TodoItemId), nameof(Id))]
public partial class TodoItemPhoto
{
    public string TodoItemId { get; set; } = default!;

    [ForeignKey(nameof(TodoItemId))]
    public TodoItem? TodoItem { get; set; }

    [MaxLength(64)]
    public string Id { get; set; } = default!;

    [MaxLength(64)]
    public string Sha256 { get; set; } = default!;

    public long Size { get; set; }

    [MaxLength(128)]
    public string ContentType { get; set; } = default!;

    [MaxLength(256)]
    public string FileName { get; set; } = default!;
}
