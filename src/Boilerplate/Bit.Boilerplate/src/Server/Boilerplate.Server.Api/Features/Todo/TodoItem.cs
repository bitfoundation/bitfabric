//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Todo;

//#if (offlineDb == true)
/// <remarks>The devices hear of a change the server makes here only once it's published to them (See OfflineSyncExtensions.AddUserItems).</remarks>
//#endif
public partial class TodoItem
{
    public string Id { get; set; } = default!;

    [Required]
    public string? Title { get; set; }
    public bool IsDone { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public long Version { get; set; }

    //#if (offlineDb == true)
    public List<TodoItemPhoto> Photos { get; set; } = [];
    //#endif

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }
    public Guid UserId { get; set; }
}
