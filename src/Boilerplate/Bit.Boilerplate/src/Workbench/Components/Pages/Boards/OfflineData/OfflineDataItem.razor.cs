namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>A to-do item as the offline data guide draws it: its title, and its photos in the state a place has them.</summary>
public partial class OfflineDataItem
{
    /// <summary>None for a place that has the photo but not the item yet.</summary>
    [Parameter] public string? Title { get; set; }

    [Parameter] public bool IsDone { get; set; }

    [Parameter] public OfflinePhoto[] Photos { get; set; } = [];

    private static string GetPhotoLabel(OfflinePhoto photo) => photo switch
    {
        OfflinePhoto.Named => "The photo's name, without the photo",
        OfflinePhoto.Moving => "The photo, on its way",
        _ => "The photo"
    };
}
