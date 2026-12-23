using Bit.Bsync;

namespace Boilerplate.Shared.Features.Todo;

/// <summary>
/// A to-do item as the devices keep it, and as they and the server exchange it. Its photos are only named here: their
/// bytes are saved, uploaded and downloaded on their own by <c>Bit.Bsync.Attachments</c>.
/// </summary>
[DtoResourceType(typeof(AppStrings))]
public partial class OfflineTodoItemDto : IBsyncEntity
{
    public const int MaxPhotosCount = 10;

    public const long MaxPhotoSizeBytes = 11 * 1024 * 1024;

    /// <summary>Given by the device that adds the item, which may be offline, so it can't come from the database.</summary>
    public string Id { get; set; } = BsyncIds.NewGuid("D");

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Title))]
    public string? Title { get; set; }

    public bool IsDone { get; set; }

    public List<BsyncBlobReference> Photos { get; set; } = [];

    /// <summary>When a device last changed it. Set as the item is saved.</summary>
    public BsyncHlcTimestamp UpdatedAt { get; set; }

    public bool Deleted { get; set; }

    /// <summary>Keeps what a newer version of the app added, when this one saves the item.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }
}
