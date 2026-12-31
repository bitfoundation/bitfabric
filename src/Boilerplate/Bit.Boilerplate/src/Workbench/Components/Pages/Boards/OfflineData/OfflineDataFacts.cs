namespace Boilerplate.Workbench.Components.Pages.Boards.OfflineData;

/// <summary>What a place holds of a photo: nothing, only its name, a part of it on its way, or all of it.</summary>
public enum OfflinePhoto { None, Named, Moving, Here }

/// <summary>What one place, a device or the server, holds at a step of the journey, and the line it says about it.</summary>
public sealed record OfflinePlace(bool HasItem, OfflinePhoto Photo, string Says);

/// <summary>A step of an item and its photo from the tap to the other device: what happens, where, and the code that does it.</summary>
public sealed record OfflineStep(string Name, string Note, string Code, OfflinePlace Mine, OfflinePlace Server, OfflinePlace Other);

/// <summary>A piece of the code: the group it is listed in, what it does, and the lines that show it.</summary>
public sealed record OfflinePiece(string Group, string Name, string Does, GuideExcerpt Excerpt);

/// <summary>A state the user sees on the page: its texts, as the app says them, and what it means.</summary>
public sealed record OfflineScreen(string Name, string IconName, string SyncText, string Means, bool PhotoIsMissing = false, string? Message = null, string[]? Actions = null, bool IsError = false);

/// <summary>A case to pick, and what it means in each of the places the visual names.</summary>
public sealed record OfflineCase(string Name, string[] Texts);

/// <summary>How an app sends what waits while it is closed, and while it is open.</summary>
public sealed record OfflinePlatform(string IconName, string Name, string? Scheduler, string Closed);

/// <summary>
/// What the offline data board shows, read from the code it points at. The board exists only in a project with offline data.
/// The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class OfflineDataFacts
{
    public const string Title = "Offline data";
    public const string Lead = "How a to-do item and its photos are kept on the device and reach the user's other devices, and how to make your own data work the same way.";
    public const string Summary = "How data works with no connection: the device's own copy, syncing items and photos, one item changed on two devices, another kind of data, new fields, phones in the background and what is deleted, stop by stop.";

    public const string ItemFile = "src/Shared/Features/Todo/OfflineTodoItemDto.cs";
    public const string JsonFile = "src/Shared/Features/OfflineSync/OfflineSyncJsonContext.cs";
    public const string RoutesFile = "src/Shared/Features/OfflineSync/OfflineSyncRoutes.cs";
    public const string ListFile = "src/Client/Boilerplate.Client.Core/Components/Pages/OfflineTodoList.razor.cs";
    public const string PhotoFile = "src/Client/Boilerplate.Client.Core/Components/Pages/OfflineTodoPhoto.razor.cs";
    public const string OfflineDbFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/OfflineSync/OfflineDb.cs";
    public const string AccountFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/OfflineSync/OfflineAccount.cs";
    public const string ConflictsFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/OfflineSync/OfflineTodoItemConflicts.cs";
    public const string CoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    public const string BackgroundSyncFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/OfflineBackgroundSync.cs";
    public const string EndpointsFile = "src/Server/Boilerplate.Server.Api/Features/OfflineSync/OfflineSyncExtensions.cs";
    public const string PhotosHandlerFile = "src/Server/Boilerplate.Server.Api/Features/Todo/OfflineTodoItemPhotosWriteHandler.cs";
    public const string FilesStoreFile = "src/Server/Boilerplate.Server.Api/Features/OfflineSync/SyncedFilesStore.cs";
    public const string RetentionFile = "src/Server/Boilerplate.Server.Api/Features/OfflineSync/OfflineSyncRetentionJobRunner.cs";
    public const string PersonalDataFile = "src/Server/Boilerplate.Server.Api/Features/OfflineSync/OfflineSyncPersonalDataSource.cs";
    public const string TestsFolder = "src/Tests/Features/Todo/";
    public const string BsyncGuide = "https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/guide.md";

    // ---- From the tap to the other device

    public const string ItemTitle = "Paint the fence";

    private static readonly OfflinePlace nothing = new(false, OfflinePhoto.None, "Nothing yet");
    private static readonly OfflinePlace everything = new(true, OfflinePhoto.Here, "Has both");

    public static readonly OfflineStep[] OnlineSteps =
    [
        new("Saved", "The photo is shrunk and saved on the device, then the item that names it. The list shows both at once.", "OfflineTodoList.AddPhotos",
            new(true, OfflinePhoto.Here, "Syncing…"), nothing, nothing),
        new("The photo goes first", "It's sent in pieces. If the connection drops, it continues where it stopped.", "OfflineAccount, ReadyToPush",
            new(true, OfflinePhoto.Here, "Syncing…"), new(false, OfflinePhoto.Moving, "Receives the photo"), nothing),
        new("Then the item", "The server checks the item and saves it in its own tables.", "OfflineSyncExtensions.AddUserItems",
            new(true, OfflinePhoto.Here, "Synced"), everything, nothing),
        new("The other device hears", "It gets the item by itself. The photo is only a name there for now.", "OfflineTodoList.Refresh",
            new(true, OfflinePhoto.Here, "Synced"), everything, new(true, OfflinePhoto.Named, "Has the item")),
        new("The photo is shown", "It's downloaded the first time it's shown, and kept for the next time.", "OfflineTodoPhoto",
            new(true, OfflinePhoto.Here, "Synced"), everything, everything)
    ];

    public static readonly OfflineStep[] OfflineSteps =
    [
        new("Saved", "The same as online. The page never asks the server, so it doesn't need it.", "OfflineTodoList.AddPhotos",
            new(true, OfflinePhoto.Here, "Offline"), nothing, nothing),
        new("Waiting", "The user can close the app or restart the device. The item and its photo are still there.", "OfflineAccount",
            new(true, OfflinePhoto.Here, "Offline"), nothing, nothing),
        new("Back online", "Sync starts by itself, and the photo goes first.", "OfflineDb, IS_ONLINE_CHANGED",
            new(true, OfflinePhoto.Here, "Syncing…"), new(false, OfflinePhoto.Moving, "Receives the photo"), nothing),
        new("Then the item", "The server checks the item and saves it in its own tables.", "OfflineSyncExtensions.AddUserItems",
            new(true, OfflinePhoto.Here, "Synced"), everything, nothing),
        new("The other device", "It gets the item by itself, and the photo when it shows it.", "OfflineTodoList, OfflineTodoPhoto",
            new(true, OfflinePhoto.Here, "Synced"), everything, everything)
    ];

    // ---- Where each piece lives

    private const string Device = "On the device";
    private const string Shared = "Shared by both";
    private const string Server = "On the server";

    public static readonly GuideExcerpt Item = new(ItemFile, """
        public partial class OfflineTodoItemDto : IBsyncEntity, IValidatableObject
        {
            public string Id { get; set; } = BsyncIds.NewGuid("D");
            public string? Title { get; set; }
            public bool IsDone { get; set; }
            public List<BsyncBlobReference> Photos { get; set; } = [];
            public BsyncHlcTimestamp UpdatedAt { get; set; }
            public bool Deleted { get; set; }

            [JsonExtensionData]
            public Dictionary<string, JsonElement>? Unknown { get; set; }
        }
        """, [1, 6, 10, 11]);

    public static readonly GuideExcerpt PhotosHandler = new(PhotosHandlerFile, """
        var decision = await itemsHandler.HandleAsync(write, cancellationToken);
        // ...
        if (await dbContext.SyncedFiles.AnyAsync(file => file.UserId == userId && file.Sha256 == photo.Sha256 && file.Size == photo.Size, cancellationToken) is false)
            return BsyncWriteDecision<OfflineTodoItemDto>.RetryLater(BsyncPushErrorCodes.DependencyMissing); // Its bytes aren't here yet.
        """, [1, 4]);

    public static readonly OfflinePiece[] Pieces =
    [
        new(Device, "OfflineTodoList", "The page. It reads and saves on the device, and never calls the api.", new(ListFile, """
            account = await offlineDb.Open(CurrentCancellationToken);
            changes = account.TodoItems.Subscribe(() => _ = InvokeAsync(WrapHandled(Refresh)));
            // ...
            await account.TodoItems.SaveAsync(new() { Title = newTodoTitle }, CurrentCancellationToken);
            // ...
            var savedPhoto = await account!.Files.ImportAsync(new MemoryStream(photo.Content!), photo.FileName!, photo.ContentType!, CurrentCancellationToken);
            // ...
            await UpdateTodoItem(addingPhotosToId, item => item.Photos.Add(savedPhoto));
            """, [2, 4, 6, 8])),
        new(Device, "OfflineDb", "Opens the data of whoever is signed in, and closes it when they sign out.", new(OfflineDbFile, """
            if (account?.UserId == userId)
                return account;

            await CloseAccount();

            account = await OfflineAccount.Open(userId, GetScope(userId), httpClient, tokenProvider, jsRuntime, loggerFactory, GetSignedInUserId);
            """, [6])),
        new(Device, "OfflineAccount", "One user's items and photos on this device, and the sync that runs by itself.", new(AccountFile, """
            public IBsyncCollection<OfflineTodoItemDto> TodoItems => GetCollection<OfflineTodoItemDto>();
            // ...
            AddCollection<OfflineTodoItemDto>(bsync, OfflineSyncRoutes.TodoItems, options => Configure(options, OfflineSyncRoutes.TodoItems,
                new BsyncDelegateConflictHandler<OfflineTodoItemDto>(OfflineTodoItemConflicts.Resolve), item => item.Photos));
            """, [1, 3, 4])),
        new(Device, "OfflineTodoItemConflicts", "Decides what stays when two devices changed one item.", new(ConflictsFile, """
            private static readonly BsyncThreeWayMergeOptions mergeOptions = new() { Sets = new HashSet<string> { "/photos" } };

            public static BsyncConflictResolution<OfflineTodoItemDto> Resolve(BsyncConflictContext<OfflineTodoItemDto> context)
            """, [3])),
        new(Shared, "OfflineTodoItemDto", "The item, as a device keeps it and sends it. A photo is only named here.", Item),
        new(Shared, "OfflineSyncJsonContext", "The JSON of everything that is synced.", new(JsonFile, """
            [JsonSerializable(typeof(OfflineTodoItemDto))]
            [JsonSerializable(typeof(BsyncPullRequest))]
            [JsonSerializable(typeof(BsyncPullResult<OfflineTodoItemDto>))]
            [JsonSerializable(typeof(BsyncPushRequest<OfflineTodoItemDto>))]
            [JsonSerializable(typeof(BsyncPushResult<OfflineTodoItemDto>))]
            public partial class OfflineSyncJsonContext : JsonSerializerContext
            """, [1])),
        new(Server, "OfflineSyncExtensions", "Checks what a device sends and saves it in the app's tables. A user reaches only their own data, with the permission it asks for.", new(EndpointsFile, """
            .AddUserItems<OfflineTodoItemDto, TodoItem>(OfflineSyncRoutes.TodoItems, AppFeatures.Todo.Todo_Manage_Self, UseConnection,
                item => item.UserId, (item, userId) => item.UserId = userId,
                items => items with { WriteHandler = new OfflineTodoItemPhotosWriteHandler(items.WriteHandler!, UseConnection) }));
            """, [1, 2])),
        new(Server, "OfflineTodoItemPhotosWriteHandler", "Saves which photos an item has. Only data with files needs one.", PhotosHandler),
        new(Server, "SyncedFilesStore", "Keeps the photos where the app keeps its other files, once per content.", new(FilesStoreFile, """
            private const string FolderPath = "offline-sync";

            private static string GetPath(string sha256) => $"{FolderPath}/{ObjectKey(sha256)}";
            """, [3]))
    ];

    public static readonly GuideExcerpt Publish = new("In your own server code", """
        [AutoInject] private IBsyncAuthority<OfflineTodoItemDto> authority = default!;
        // ...
        await dbContext.SaveChangesAsync(cancellationToken);
        await ((IBsyncPublisher<OfflineTodoItemDto>)authority).UpsertAsync(item.UserId.ToString(), dto, cancellationToken: cancellationToken);
        """, [4]);

    // ---- What the user sees

    public static readonly OfflineScreen[] Screens =
    [
        new("Synced", BitIconName.CheckMark, nameof(AppStrings.OfflineTodoSynced), "Everything on this device is on the server too."),
        new("Syncing", BitIconName.Sync, nameof(AppStrings.OfflineTodoSyncing), "The user goes on working. Nothing waits for it."),
        new("Offline", BitIconName.CloudNotSynced, nameof(AppStrings.OfflineTodoOffline), "No error: adding, editing and deleting all work."),
        new("Photo not here yet", BitIconName.CloudNotSynced, nameof(AppStrings.OfflineTodoOffline), "Another device added the photo, and this one is offline.", PhotoIsMissing: true, Message: nameof(AppStrings.OfflineTodoPhotoNotDownloaded)),
        new("Can't sync", BitIconName.Warning, nameof(AppStrings.OfflineTodoSyncFailed), "Something stopped it, such as a device with no space left. What is saved stays saved."),
        new("Renamed twice", BitIconName.Warning, nameof(AppStrings.OfflineTodoNeedsDecision), "The item waits for the user's choice. The rest of the list keeps syncing.", Message: nameof(AppStrings.OfflineTodoRenamedTwice), Actions: [nameof(AppStrings.OfflineTodoChooseTitle)]),
        new("Refused", BitIconName.Warning, nameof(AppStrings.OfflineTodoNeedsDecision), "The change stays on this device until the user sends it again or takes it back.", Message: nameof(AppStrings.OfflineTodoRejected), Actions: [nameof(AppStrings.TryAgain), nameof(AppStrings.Undo)], IsError: true)
    ];

    // ---- Two devices, one item

    public static readonly string[] Changes = ["Renamed it", "Ticked it", "Added a photo", "Deleted it"];

    public static readonly GuideExcerpt ConflictRule = new(ConflictsFile, """
        if (merge.Conflicts.Contains("/title"))
        {
            // Two different titles: OfflineTodoList asks the user which one to keep.
            // To keep the later one without asking, replace this return with:
            // if (mineIsLater) merge.Merged.Title = mine.Title;
            return BsyncConflictResolution<OfflineTodoItemDto>.Defer();
        }
        """, [5, 6]);

    public static readonly GuideExcerpt ConflictPrompt = new("Ask your AI agent", """
        When two devices rename the same to-do item, keep the latest title instead of asking the user.
        Change OfflineTodoItemConflicts.Resolve and its tests.
        """, []);

    // ---- Another kind of data

    public static readonly OfflinePiece[] Recipe =
    [
        new("", "1. The note", "What a device keeps and sends. Unknown keeps what a newer app adds.", new("src/Shared/Features/Notes/NoteDto.cs", """
            public partial class NoteDto : IBsyncEntity
            {
                public string Id { get; set; } = BsyncIds.NewGuid("D");
                public string? Text { get; set; }
                public BsyncHlcTimestamp UpdatedAt { get; set; }
                public bool Deleted { get; set; }

                [JsonExtensionData]
                public Dictionary<string, JsonElement>? Unknown { get; set; }
            }
            """, [1, 4])),
        new("", "2. Its name and JSON", "The address it syncs at, and the types the JSON context has to know.", new("OfflineSyncRoutes.cs and OfflineSyncJsonContext.cs", """
            public const string Notes = "notes";

            [JsonSerializable(typeof(NoteDto))]
            [JsonSerializable(typeof(BsyncPullResult<NoteDto>))]
            [JsonSerializable(typeof(BsyncPushRequest<NoteDto>))]
            [JsonSerializable(typeof(BsyncPushResult<NoteDto>))]
            """, [1, 3])),
        new("", "3. The server", "A Note table with its migration, and the permission a user needs for their notes.", new("OfflineSyncExtensions.cs", """
            .AddUserItems<NoteDto, Note>(OfflineSyncRoutes.Notes, AppFeatures.Notes.Notes_Manage_Self, UseConnection,
                note => note.UserId, (note, userId) => note.UserId = userId)
            """, [1])),
        new("", "4. The device", "Opened, synced, paused and deleted together with the to-do items. The later change to a note wins.", new("OfflineAccount.cs", """
            public IBsyncCollection<NoteDto> Notes => GetCollection<NoteDto>();
            // ...
            AddCollection<NoteDto>(bsync, OfflineSyncRoutes.Notes, options => Configure(options, OfflineSyncRoutes.Notes,
                new BsyncLastWriteWinsConflictHandler<NoteDto>()));
            """, [1, 3])),
        new("", "5. The page", "It reads and saves on the device, and renders again when something changes.", new("NotesPage.razor.cs", """
            account = await offlineDb.Open(CurrentCancellationToken);
            changes = account.Notes.Subscribe(() => _ = InvokeAsync(WrapHandled(Refresh)));

            notes = [.. await account.Notes.QueryAsync(new(), CurrentCancellationToken)];

            await account.Notes.SaveAsync(new() { Text = text }, CurrentCancellationToken);
            """, [2, 4, 6]))
    ];

    public static readonly GuideExcerpt RecipePrompt = new("Ask your AI agent", """
        Make my notes work offline, the way to-do items do: the same pieces, the same tests,
        and in the user's personal data export. When two devices change one note, keep the latest text.
        """, []);

    // ---- New fields

    public static readonly string[] FieldPlaces = ["On the devices", "On the server", "An app not updated yet"];

    public static readonly OfflineCase[] Fields =
    [
        new("Add a field",
        [
            "Nothing to do. Items saved before get its default value.",
            "To have it in the table: add it to `TodoItem` with the same name, then `bit migration add`.",
            "Keeps it in `Unknown`, and sends it back as it was."
        ]),
        new("Rename a field",
        [
            "Keep its name in the JSON: `[JsonPropertyName(\"title\")]`. Without it, the values saved before don't show.",
            "Rename it in `TodoItem` too, with a migration: a value is copied by its name.",
            "Goes on with the name in the JSON, which is still the same."
        ]),
        new("Change its type",
        [
            "Add a new field instead. A value saved before can't be read as another type.",
            "The same as a new field.",
            "Goes on with the field it knows."
        ]),
        new("Remove a field",
        [
            "Nothing to do. The values saved before stay in `Unknown`.",
            "Take it out of `TodoItem`, then `bit migration add`.",
            "Still sends it, and nothing breaks."
        ])
    ];

    // ---- Phones in the background

    public static readonly string[] BackgroundSteps =
    [
        "The user leaves the app, and sync pauses",
        "Changes still wait? The app asks the system for a job",
        "The system starts the app once there is a connection",
        "It sends what waits, with no window, and stops"
    ];

    public static readonly OfflinePlatform[] Platforms =
    [
        new(BitIconName.CellPhone, "Android", "WorkManager", "Can send while it's closed"),
        new(BitIconName.Tablet, "iPhone, iPad and Mac", "BGTaskScheduler", "Can send while it's closed"),
        new(BitIconName.LaptopSelected, "Windows and Linux", null, "Sends the next time it's opened"),
        new(BitIconName.Globe, "Browser", null, "Sends the next time it's opened")
    ];

    public static readonly GuideExcerpt LeaveForeground = new(BackgroundSyncFile, """
        OfflineDb.Pause();

        if (await OfflineDb.HasPendingChanges())
        {
            await scheduler.ScheduleAsync(job);
        }
        """, [3, 5]);

    // ---- What is deleted, and when

    public static readonly string[] CleanupPlaces = ["On this device", "On the server"];

    public static readonly OfflineCase[] Cleanups =
    [
        new("An item is deleted",
        [
            "It leaves the list at once, offline too.",
            "It leaves its table. Only its id stays, for 45 days, so a device that was offline deletes it too."
        ]),
        new("A photo is removed",
        [
            "It leaves the item at once. Its file goes when the device needs the space.",
            "Its file stays for 45 days: a device that was offline may still bring it back."
        ]),
        new("An upload never ends",
        [
            "The photo stays, and its upload continues where it stopped.",
            "The part that arrived is deleted after 45 days."
        ]),
        new("The user signs out",
        [
            "Nothing is deleted. Their data waits for their next sign-in, with what wasn't sent yet.",
            "Nothing is deleted."
        ]),
        new("App files are cleared",
        [
            "What waits is sent first, for a few seconds. Then the data of everyone who signed in here is deleted.",
            "Nothing is deleted."
        ]),
        new("The account is deleted",
        [
            "This user's data is deleted.",
            "Their items, photos and sync records are deleted at once."
        ])
    ];

    public static readonly GuideExcerpt Horizon = new(RetentionFile, """
        public static readonly TimeSpan OfflineHorizon = TimeSpan.FromDays(45);
        """, []);

    public static readonly BoardSource[] Sources =
    [
        new(ItemFile),
        new(JsonFile),
        new(RoutesFile),
        new(ListFile),
        new(PhotoFile),
        new(OfflineDbFile),
        new(AccountFile),
        new(ConflictsFile),
        new(CoordinatorFile),
        new(BackgroundSyncFile),
        new(EndpointsFile),
        new(PhotosHandlerFile),
        new(FilesStoreFile),
        new(RetentionFile),
        new(PersonalDataFile),
        new(TestsFolder),
        new("bit Bsync, the guide", BsyncGuide, "2026-12-23"),
        new("bit BlazeDb", "https://blazedb.bitplatform.dev", "2026-12-23")
    ];
}
