using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>A visual among the offline data guide's text (<see cref="OfflineDataVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class OfflineDataVisualView
{
    [AutoInject] private OfflineDataBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private OfflineStep[] Steps => store.IsOffline ? OfflineDataFacts.OfflineSteps : OfflineDataFacts.OnlineSteps;

    private int Step => Math.Clamp(store.Step, 0, Steps.Length - 1);
    private int Piece => Math.Clamp(store.Piece, 0, OfflineDataFacts.Pieces.Length - 1);
    private int Screen => Math.Clamp(store.Screen, 0, OfflineDataFacts.Screens.Length - 1);
    private int Mine => Math.Clamp(store.Mine, 0, OfflineDataFacts.Changes.Length - 1);
    private int Other => Math.Clamp(store.Other, 0, OfflineDataFacts.Changes.Length - 1);
    private int Recipe => Math.Clamp(store.Recipe, 0, OfflineDataFacts.Recipe.Length - 1);
    private int Field => Math.Clamp(store.Field, 0, OfflineDataFacts.Fields.Length - 1);
    private int Cleaned => Math.Clamp(store.Cleanup, 0, OfflineDataFacts.Cleanups.Length - 1);

    /// <summary>The places of the journey at the picked step, each with whether it is sending to the next one; none for the last.</summary>
    private (string IconName, string Name, OfflinePlace Place, bool? IsSending)[] Places
    {
        get
        {
            var step = Steps[Step];

            return
            [
                (BitIconName.CellPhone, "This device", step.Mine, step.Server.Photo is OfflinePhoto.Moving || (step.Server.HasItem && step.Other.HasItem is false)),
                (BitIconName.Server, "The server", step.Server, step.Other.HasItem),
                (BitIconName.LaptopSelected, "Another device", step.Other, null)
            ];
        }
    }

    protected override void OnInitialized()
    {
        Subscribe(store);
        base.OnInitialized();
    }

    /// <summary>The app's own text in English, the language of the guides, whatever language the Workbench is in.</summary>
    private static string GetAppText(string key) => AppStrings.ResourceManager.GetString(key, CultureInfo.InvariantCulture)!;
}

/// <summary>
/// How a conflict ends, worked out by the project's own rule: the item both devices have after it, or none, the question
/// when the user has to choose, and why.
/// </summary>
public sealed record OfflineEnding(OfflineTodoItemDto? Item, string? Question, string Why)
{
    private const int Renamed = 0, Ticked = 1, AddedPhoto = 2, Deleted = 3;

    public static OfflineEnding Of(int mine, int other, bool otherIsLater, bool keepsLatestTitle)
    {
        var before = Before();
        var local = Change(mine, "Paint the gate", "photo-2", otherIsLater ? 2 : 3);
        var server = Change(other, "Paint the fence white", "photo-3", otherIsLater ? 3 : 2);

        var resolution = OfflineTodoItemConflicts.Resolve(new(RealMaster: server, AssumedMaster: before, Fork: local));

        if (resolution.Outcome is BsyncConflictOutcome.Defer)
        {
            var latest = OfflineTodoItemConflicts.Merge(new("1", local, server, before), (otherIsLater ? server : local).Title);

            return keepsLatestTitle
                ? new(latest, null, "The latest title stays, without a question.")
                : new(latest, $"{local.Title}, or {server.Title}?", "The title the user picks. Until then, the item asks.");
        }

        var item = resolution.Outcome switch
        {
            BsyncConflictOutcome.UseMaster => server,
            BsyncConflictOutcome.KeepFork => local,
            _ => resolution.Resolved!
        };

        if (mine is Deleted && other is Deleted)
            return new(null, null, "Both deleted it.");

        if (mine is Deleted || other is Deleted)
            return item.Deleted
                ? new(null, null, "It was deleted after it was changed, and the later one stays.")
                : new(item, null, "It was changed after it was deleted, and the later one stays.");

        return new(item, null, mine == other && mine is Ticked ? "Both did the same." : "Both changes stay.");
    }

    private static OfflineTodoItemDto Before() => new()
    {
        Id = "1",
        Title = OfflineDataFacts.ItemTitle,
        Photos = [Photo("photo-1")],
        UpdatedAt = new(1, 0, "before")
    };

    private static OfflineTodoItemDto Change(int change, string title, string photo, long at)
    {
        var item = Before();
        item.UpdatedAt = new(at, 0, "device");

        switch (change)
        {
            case Renamed: item.Title = title; break;
            case Ticked: item.IsDone = true; break;
            case AddedPhoto: item.Photos.Add(Photo(photo)); break;
            case Deleted: item.Deleted = true; break;
        }

        return item;
    }

    private static BsyncBlobReference Photo(string id) => new(id, new string('0', 64), 1, "image/webp", $"{id}.webp");
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class OfflineDataVisuals
{
    /// <summary>An item and its photo from the tap to the other device, online or offline, to step through.</summary>
    public const string Journey = "journey";

    /// <summary>The code by where it runs, each piece with its lines.</summary>
    public const string Pieces = "pieces";

    /// <summary>What the page shows in each state, in the app's own words.</summary>
    public const string Screens = "screens";

    /// <summary>What each of two devices did to one item, to pick, and what both end up with.</summary>
    public const string Conflict = "conflict";

    /// <summary>The five pieces another kind of data needs, each with its code.</summary>
    public const string Recipe = "recipe";

    /// <summary>A change of the item's fields, to pick, and what it needs in each place.</summary>
    public const string Fields = "fields";

    /// <summary>How a phone sends what waits while the app is closed, and what the other platforms do.</summary>
    public const string Background = "background";

    /// <summary>What can happen to an item, a photo or a user, to pick, and what is deleted where.</summary>
    public const string Cleanup = "cleanup";
}
