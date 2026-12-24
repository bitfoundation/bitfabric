namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>How the app's data works offline and syncs, stop by stop, read from the code each stop points at.</summary>
public static class OfflineDataTourFacts
{
    public static readonly GuideStop Journey = new("journey", "The journey", BitIconName.Sync, "From the tap to the other device",
        "Everything is saved on the device first. Sync comes after, by itself.",
        [
            new GuideVisual(OfflineDataVisuals.Journey),
            new GuideCallout(false, "Try it yourself", $"In Development the app runs on Blazor Server, where nothing works without the server. Set `BlazorMode` to `BlazorWebAssembly` in `{BlazorModesFacts.DevAppSettingsFile}`, open `/offline-todo` in two browsers as the same user, and turn one of them offline in its dev tools."),
            new GuideText($"[bit Bsync]({OfflineDataFacts.BsyncGuide}) syncs, and [bit BlazeDb](https://blazedb.bitplatform.dev) keeps the data on the device. The web app downloads both the first time they're needed.")
        ],
        new("closed", "A user with no connection adds an item with a photo, then closes the app. What happens to them?",
        [
            new("wait", "Both wait on the device, and are sent later", true, "They were saved there before anything was sent, so closing the app loses nothing."),
            new("photo", "The item waits, but the photo has to be added again", false, "The photo is saved on the device even before the item that names it."),
            new("lost", "Both are lost: they never reached the server", false, "The device's own copy is what the page reads and writes, with or without a server.")
        ]));

    public static readonly GuideStop Pieces = new("pieces", "The code", BitIconName.FileCode, "Where each piece lives",
        "The page works with the device. The rest keeps the device and the server the same.",
        [
            new GuideVisual(OfflineDataVisuals.Pieces),
            new GuideCallout(true, "Your server code changed an item? Publish it", "`SaveChanges` changes the table, but no device hears of it. Send them the item too, or its id with `DeleteAsync`:"),
            new GuideCode(OfflineDataFacts.Publish)
        ],
        new("publish", "A background job ticks old items in the database. Users still see them as not done. What's missing?",
        [
            new("publish", "Publishing each item to the devices", true, "Devices get what other devices sent and what the server published, and a job's update is neither."),
            new("wait", "Nothing: they see it after their next sync", false, "A sync brings what was sent or published. A plain update of the table is neither."),
            new("migration", "A migration", false, "The table is right already. It's the devices that don't know.")
        ]));

    public static readonly GuideStop Screens = new("screens", "On screen", BitIconName.CellPhone, "What the user sees",
        "One quiet line says how sync stands. A lost connection is not an error.",
        [
            new GuideVisual(OfflineDataVisuals.Screens),
            new GuideList(
                "Only two things ever ask something of the user: one item renamed on two devices, and a change the server refused.",
                "Each user of a device has their own data there. It waits, with what wasn't sent yet, until they sign in again.")
        ],
        new("refused", "The server refuses an item that was saved offline yesterday. How does the user find out?",
        [
            new("item", "The item says so, with Try again and Undo", true, "The change stays on the device that made it until the user decides."),
            new("saving", "From an error as they save it", false, "Saving worked: it only needs the device. The server's answer came a day later."),
            new("gone", "The item disappears from the list", false, "What the user wrote is never dropped without a word.")
        ]));

    public static readonly GuideStop Conflicts = new("conflicts", "Two devices", BitIconName.BranchMerge, "One item, changed on two devices",
        "Different changes are merged. Two titles are a question for the user.",
        [
            new GuideVisual(OfflineDataVisuals.Conflict),
            new GuideText("Another rule fits your app better? It's one place in the code, and the comment there says how:"),
            new GuideCode(OfflineDataFacts.ConflictRule),
            new GuideCode(OfflineDataFacts.ConflictPrompt)
        ],
        new("merge", "One device ticks an item offline. Another adds a photo to it. What do both show in the end?",
        [
            new("both", "The item ticked, with the photo", true, "They changed different parts of it, so both changes stay."),
            new("last", "Only the change that was sent last", false, "The two are compared part by part, not as a whole."),
            new("ask", "A question about which one to keep", false, "It's asked only when both devices changed the title.")
        ]));

    public static readonly GuideStop Recipe = new("recipe", "Your own data", BitIconName.PageAdd, "Make another kind of data work offline",
        "Notes, for example: five small pieces, and the app opens, syncs and deletes them with the to-do items.",
        [
            new GuideVisual(OfflineDataVisuals.Recipe),
            new GuideCode(OfflineDataFacts.RecipePrompt),
            new GuideList(
                "A property is saved in the table's column of the same name and type. For anything else, give the notes a write handler of their own, the way the to-do items have one for their photos.",
                "The rules on `NoteDto`, such as `[Required]`, are checked on the server too. A note that breaks one is refused, and stays on the device that sent it.",
                "Each kind of data has a permission of its own. A user who loses it keeps none of that data on their devices."),
            new GuideCallout(true, "Notes with photos? Four more places", "A photo no item names is deleted as nobody's. So add your notes to `SyncedFile.GetUnused` and `OfflineAccount.ReleaseFiles`, save which photos a note has the way `OfflineTodoItemPhotosWriteHandler` does, and let their permission reach the files' address in `OfflineSyncExtensions`.")
        ],
        new("background", "Your notes sync while the app is open. What do they need for a phone to send them in the background too?",
        [
            new("nothing", "Nothing", true, "The app's one background job sends whatever waits in the account, and the notes are in it."),
            new("job", "A background job of their own", false, "One job serves the whole device, whatever kinds of data it has."),
            new("page", "The notes page, opened once", false, "The job runs with no page. It goes by what waits on the device.")
        ]));

    public static readonly GuideStop Fields = new("fields", "New fields", BitIconName.AddField, "New fields, with no migration on the device",
        "A device keeps each item as JSON. Only the server's tables have migrations.",
        [
            new GuideVisual(OfflineDataVisuals.Fields),
            new GuideText($"For a bigger change, describe it once with `BsyncSchemaMigrations`, and the server speaks to each app in the shape it knows. [Its guide]({OfflineDataFacts.BsyncGuide}) shows how.")
        ],
        new("field", "You add a DueDate to the to-do item. What do the users' devices need?",
        [
            new("nothing", "Nothing", true, "The item is JSON there. One saved before has no due date, and an older app sends it back as it was."),
            new("migration", "A migration of their own", false, "Migrations are for the server's tables. The device has no tables to change."),
            new("clear", "Users have to clear the app's files", false, "Their data stays as it is, and is read with the new field empty.")
        ]));

    public static readonly GuideStop Background = new("background", "Closed app", BitIconName.CellPhone, "While the app is closed",
        "A phone may send what waits without being opened. The system decides when.",
        [
            new GuideVisual(OfflineDataVisuals.Background),
            new GuideCode(OfflineDataFacts.LeaveForeground),
            new GuideList(
                "The system may never run the job. So every app also sends what waits as it starts, whatever page it opens on: `AppClientCoordinator` does it.",
                "The job's name on Apple's systems, `Boilerplate.OfflineSync`, is in both `Info.plist` files too. Change them together.")
        ],
        new("sent", "A user adds an item offline on their phone, closes the app, and gets a connection. When is it sent?",
        [
            new("system", "When the system runs the job, or when the user opens the app", true, "Whichever comes first. The system picks its own moment."),
            new("now", "At once: the phone tells the app", false, "A closed app isn't told. The system starts it when it finds it a good time."),
            new("page", "Only when the user opens the to-do page", false, "The app sends what waits as it starts, on any page.")
        ]));

    public static readonly GuideStop Cleanup = new("cleanup", "Deleting", BitIconName.Delete, "What is deleted, and when",
        "The server keeps a little longer what a device that was offline may still need.",
        [
            new GuideVisual(OfflineDataVisuals.Cleanup),
            new GuideText("`OfflineSyncRetentionJobRunner` cleans up on the server every day. How long it keeps things is one line:"),
            new GuideCode(OfflineDataFacts.Horizon),
            new GuideText("A device that was offline for longer gets everything again, and still sends what it changed.")
        ],
        new("tablet", "An item was deleted on the web three weeks ago. A tablet was offline since then. What happens when it connects?",
        [
            new("goes", "The item leaves the tablet too", true, "The server still knows that this item was deleted, and tells the tablet."),
            new("back", "The tablet brings the item back", false, "It didn't change the item, so it has nothing to send. It only hears that it's deleted."),
            new("again", "The tablet gets everything again", false, "That's for a device that was offline for longer than the server keeps deletions.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Journey, Pieces, Screens, Conflicts, Recipe, Fields, Background, Cleanup];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Save, "Everything is saved on the device first, a photo before the item that names it."),
        new(BitIconName.Server, "The server checks each change before it saves it. What your server code changes has to be published."),
        new(BitIconName.CloudNotSynced, "A lost connection is not an error. One quiet line says how sync stands."),
        new(BitIconName.BranchMerge, "Different changes are merged. Two titles ask the user, and the rule is in OfflineTodoItemConflicts."),
        new(BitIconName.PageAdd, "Another kind of data is five small pieces, with a permission of its own."),
        new(BitIconName.AddField, "A new field needs no migration on the device, only one for the server's table."),
        new(BitIconName.CellPhone, "A phone may send what waits while the app is closed. Every app sends it as it starts."),
        new(BitIconName.Delete, "The server keeps deletions and unused photos for as long as OfflineHorizon says.")
    ];
}
