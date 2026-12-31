using Bit.Bsync;

namespace Boilerplate.Shared.Features.Todo;

/// <summary>
/// A to-do item as the devices keep it, and as they and the server exchange it. Its photos are only named here: their
/// bytes are saved, uploaded and downloaded on their own by <c>Bit.Bsync.Attachments</c>.
/// The devices keep items saved with today's names, so a property that gets another name keeps the one it has in the JSON.
/// </summary>
[DtoResourceType(typeof(AppStrings))]
public partial class OfflineTodoItemDto : IBsyncEntity, IValidatableObject
{
    /// <summary>
    /// How many the page lets a user add. An item may have more, as it keeps the photos of both devices when two add some
    /// while offline, so the server refuses it only above <see cref="MaxSyncedPhotosCount"/>.
    /// </summary>
    public const int MaxPhotosCount = 10;

    public const int MaxSyncedPhotosCount = 100;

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

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Photos.Count > MaxSyncedPhotosCount
            || Photos.DistinctBy(photo => photo.Id).Count() != Photos.Count
            || Photos.Exists(photo => photo.ContentType.StartsWith("image/", StringComparison.Ordinal) is false
                || photo is not { Id.Length: > 0 and <= 64, Sha256.Length: 64, ContentType.Length: <= 128, FileName.Length: <= 256 }
                || photo.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_') is false)) // The data export names a file by it.
        {
            yield return new ValidationResult(errorMessage: null, memberNames: [nameof(Photos)]);
        }
    }
}
