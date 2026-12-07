//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Mapperly;

/// <summary>
/// How the project moves data between its entities and the client, stop by stop, read from the code each stop points at, in
/// the template's conditions of what each part describes.
/// </summary>
public static class MapperlyTourFacts
{
    public static readonly GuideStop Dtos = new("dtos", "DTOs", BitIconName.Contact, "DTOs: what crosses the wire",
        "The client and the server talk in DTOs, never in entities.",
        [
            new GuideText("A DTO is the shape an api sends and receives. It keeps the database's entities out of the api's contract, so either can change without breaking the other, and the client sees only what its DTO carries. Its attributes are the rules the client's form and the server both check, and its shape documents the api."),
            new GuideVisual(MapperlyVisuals.Wire),
            new GuideText("DTOs live in `src/Shared/Features/<Feature>/`, which both the client and the server reference:"),
            new GuideCode(MapperlyFacts.Dto),
            new GuideList(
            [
                "`[DtoResourceType(typeof(AppStrings))]` ties the DTO to the app's translations: its `[Display]` names and error messages are keys of `AppStrings`, so they show in the user's language. The Localization board (`/boards/localization`) has the rest.",
                "`[Required]`, `[MaxLength]`, `[EmailAddress]` and `[Phone]` check a value before it's saved, in the form and again on the server.",
                .. MapperlyFacts.DtoNotes
            ]),
            new GuideText("A rule that spans several members goes in `Validate`, from `IValidatableObject`: here a user needs an email or a phone number, either will do."),
            new GuideCode(MapperlyFacts.UserDtoValidate)
        ],
        new("hide", "Your entity gets an InternalNote the client must never see. What do you change in its DTO?",
        [
            new("nothing", "Nothing: leave it off the DTO", true, "Only what the DTO declares crosses the wire; Mapperly skips a member the DTO doesn't have."),
            new("ignore", "Add it to the DTO with [JsonIgnore]", false, "Then it's part of the DTO the server fills; leaving it off says the same with nothing to forget."),
            new("notmapped", "Mark it [NotMapped] on the entity", false, "That keeps it out of the database, not out of the api.")
        ]));

    public static readonly GuideStop Json = new("json", "AppJsonContext", BitIconName.Code, "AppJsonContext: list every type once",
        "JSON code is generated at build time, so each type sent over HTTP or SignalR is registered.",
        [
            new GuideText("The project uses System.Text.Json's source generator: the code that reads and writes each type is written when you build, not worked out by reflection while the app runs. It's faster, it's what lets the app be trimmed and compiled ahead of time (AOT), and a member it can't handle is reported when you build."),
            new GuideCode(MapperlyFacts.JsonContext),
            new GuideText("Add a `[JsonSerializable]` line whenever you:"),
            new GuideList(
                "create a DTO;",
                "return a `List<T>` of it, or a `PagedResponse<T>` (a page of rows with the total count), from an api, as each is a type of its own;",
                "send it through SignalR."),
            new GuideTable(["Context", "Holds"],
            [
                ["`AppJsonContext`", "the app's DTOs, in `Shared/Infrastructure/Dtos`"],
                ["`IdentityJsonContext`", "Identity's DTOs, like `UserDto` and the sign-in requests, in `Shared/Features/Identity/Dtos`"],
                ["`ServerJsonContext`", "what only the server reads or writes, like another service's responses, in `Server.Api/Infrastructure/Services`"]
            ]),
            new GuideText("The three share one set of options, which `ApplyDefaultOptions` (`Server.Api/Infrastructure/Extensions/JsonSerializerOptionsExtensions.cs`) repeats for the server's api and SignalR: a change to one of them goes to the others."),
            new GuideCallout(true, "A missing line builds fine", "Nothing warns you when you build. The call fails when it runs, with `Add [JsonSerializable(typeof(List<BrandDto>))] to the AppJsonContext`: the generated api client finds no JSON code for the type.")
        ],
        new("list", "BrandDto is in AppJsonContext. GetBrands returns List<BrandDto>, and the client's call fails. Why?",
        [
            new("list", "List<BrandDto> needs a [JsonSerializable] line of its own", true, "Each type the api returns is generated on its own, a list or a PagedResponse too.", IsCode: true),
            new("reflection", "The client needs reflection-based JSON turned on", false, "The project leaves it off on purpose: trimming and AOT need the generated code."),
            new("produces", "GetBrands needs [Produces(\"application/json\")]", false, "The response is JSON already; the client has no code to read this type.", IsCode: true)
        ]));

    public static readonly GuideStop Mappers = new("mappers", "Mappers", BitIconName.Switch, "Mappers: Mapperly writes the copying",
        "You declare a mapper's methods; Mapperly generates their bodies when you build, with no reflection.",
        [
            new GuideText("Each feature has a mapper next to its controller: a `static partial` class marked `[Mapper]` whose methods are `partial` extension methods. Mapperly, a source generator, writes their bodies at build time, member by member, as fast as code you'd write by hand."),
            new GuideCode(MapperlyFacts.Mapper),
            new GuideTable(["Method", "What it does"],
            [
                ["`Project()`", "reads lists: turns an `IQueryable` of entities into one of DTOs, which becomes SQL"],
                ["`Map()`", "turns one entity into its DTO, or one DTO into a new entity: to create a row, or return one"],
                ["`Patch()`", "copies a DTO onto an object that already exists: to update a row, or refresh what a page shows"]
            ]),
            new GuideText("Mapperly pairs members by name, and follows a path in a name: a DTO's `OwnerName` is filled from the entity's `Owner.Name`. Where the names differ, `[MapProperty]` pairs them."),
            new GuideText(MapperlyFacts.MapPropertyNote),
            new GuideCallout(true, "A name that doesn't match is skipped without a word", "The project turns off Mapperly's warnings for a member with no match on the other side (RMG012 and RMG020), so a renamed or mistyped member just stops being copied. Keep a DTO's names the same as its entity's, or pair them with `[MapProperty]`."),
            new GuideCode(MapperlyFacts.SilencedWarnings),
            new GuideCallout(false, "A new DTO, in order", "Its class in `Shared/Features/<Feature>/`; its `[JsonSerializable]` lines; its mapper's `Project`, `Map` and `Patch` beside the controller; then the controller that calls them."),
            new GuideText($"`{MapperlyFacts.MappersReadmeFile}` sums up the three methods, and [Mapperly's documentation](https://mapperly.riok.app/docs/intro/) has the rest of what a mapper can do.")
        ],
        new("rename", "You rename an entity's Name to Title and leave its DTO's Name. The build passes. What does the client get?",
        [
            new("empty", "Every Name comes back empty", true, "Title and Name no longer match, and the project hides the warning that would have said so."),
            new("fails", "Nothing: the build would have failed", false, "RMG012 and RMG020 are turned off in Directory.Build.props, so it builds."),
            new("position", "The same names: Mapperly pairs them by position", false, "It pairs by name only, or by [MapProperty].")
        ]));

    public static readonly GuideStop Project = new("project", "Project vs Map", BitIconName.Filter, "Project for lists, Map for one object",
        "Project turns a query into SQL that reads only the DTO's columns; Map copies an object you already hold.",
        [
            new GuideText("`Project()` keeps the query a query: EF Core translates the DTO's shape into SQL, reads only the columns the DTO needs, and builds DTOs straight from the rows, with no entities in memory. The api returns that `IQueryable` with `[EnableQuery]`, or pages it with `ToPagedResponse`, and either adds the client's OData `$filter`, `$orderby`, `$top` and `$skip` to the same SQL, so only one page leaves the database."),
            new GuideCode(MapperlyFacts.Get),
            new GuideCode(MapperlyFacts.Sql),
            new GuideText("`Map()` works on one object in memory. Creating a row maps the DTO the client sent to a new entity, saves it, and maps the saved entity back, with its new id:"),
            new GuideCode(MapperlyFacts.Create),
            new GuideText("`Project()` isn't required: a `Select` you write yourself gives the same SQL."),
            new GuideCode(MapperlyFacts.ManualSelect),
            new GuideList(
                "With Mapperly the mapping is written once, and every query and api shares it.",
                "Add a member to the entity and its DTO, and every projection reads it from the next build.",
                "What it gives up: rename a member on one side only and a `Select` by hand stops compiling, while Mapperly just skips the member (stop 3).")
        ],
        new("page", "A list endpoint has thousands of rows, shown 20 a page. Which one keeps it fast?",
        [
            new("project", "return DbContext.Brands.Project();", true, "Paging and filtering go into the SQL, so only the page's rows are read.", IsCode: true),
            new("tolist", "(await DbContext.Brands.ToListAsync()).Select(b => b.Map())", false, "That reads every row and every column before anything is paged.", IsCode: true),
            new("include", "DbContext.Brands.Include(b => b.Products).Project()", false, "A projection reads what the DTO needs by itself; Include adds nothing to it.", IsCode: true)
        ]));

    public static readonly GuideStop Patch = new("patch", "Patch", BitIconName.Edit, "Patch: update the row you loaded",
        "Load the entity, patch the DTO onto it, save: only what the DTO carries can change.",
        [
            new GuideCode(MapperlyFacts.Update),
            new GuideText("`Map()` would build a new entity from the DTO alone. `Patch()` writes onto the one EF Core already tracks, so the save updates the columns whose values changed."),
            new GuideList(
            [
                MapperlyFacts.KeptOnUpdate,
                "That's also what stops overposting: a client can't reach a member its DTO doesn't have, whatever JSON it sends.",
                "For a member that is on the DTO but stays the server's to write, put `[MapperIgnoreTarget]` (the entity's member is never written) or `[MapperIgnoreSource]` (the DTO's member is never read) on the mapper's `Map` and `Patch`, or give the update its own request DTO with only what may change, as `EditUserRequestDto` does for the profile."
            ]),
            //#if (module == "Admin")
            new GuideCode(MapperlyFacts.ServerOwned),
            //#endif
            new GuideCallout(true, "Patch is not a partial update", $"Mapperly never sees the request's JSON: the method it writes copies every member the DTO has. A member the client left out arrives as its default, `null`, `0` or the DTO's initial value, and overwrites what was stored. {MapperlyFacts.DefaultsExample} Send the whole DTO."),
            new GuideVisual(MapperlyVisuals.Patch),
            new GuideText("`Patch()` also copies the client's `Version` onto the entity, and `AppDbContext` hands it to EF Core as the value the row must still have, so the save's `WHERE` is `Id = @id AND Version = @clientVersion`:"),
            new GuideCode(MapperlyFacts.OnSavingChanges),
            new GuideCallout(true, "Keep Version on both sides", "A DTO without `Version`, or a mapper that ignores it, loses that check without a word: the last save silently wins.")
        ],
        new("missing", "A client updates a row, sending only Id, Name and Version. What happens to the DTO's other members?",
        [
            new("defaults", "They're overwritten with their defaults", true, "Patch copies every member the DTO has; the ones left out arrived as null, 0 or the DTO's initial value."),
            new("kept", "They keep what was stored", false, "Patch never sees which members the JSON had; that would need a partial update."),
            new("rejected", "The update is rejected", false, "Only a rule, like [Required], or a stale Version stops it; a missing member is just its default.")
        ]));

    public static readonly GuideStop Client = new("client", "On the client", BitIconName.Devices3, "Patch on the client: keep the object",
        "A page patches new values into the object its form or its view is bound to, rather than swapping the object.",
        [
            new GuideText("The server's mappers, in `Server.Api/Features/<Feature>/`, turn entities into DTOs and back. The client never sees an entity, so its mappers, in `src/Shared/Features/<Feature>/<Feature>Mapper.cs`, only patch one DTO onto another. `UseDeepCloning` copies nested objects too, so the two DTOs never share one."),
            new GuideCode(MapperlyFacts.SharedIdentityMapper),
            //#if (module == "Admin")
            new GuideText("The category dialog patches the category it opens into its own `category`, the object its form is bound to:"),
            new GuideCode(MapperlyFacts.Modal),
            new GuideList(
                "The form keeps its object, so its bindings, its validation messages and `EditContext.IsModified()`, which keeps the dialog open over unsaved changes, go on working.",
                "Assigning the list's row instead would bind the form to that row: it would change in the list as the user types, even if they cancel."),
            //#endif
            new GuideText("The profile page seeds its form's `EditUserRequestDto` from the signed-in user, then patches the server's answer back into that user, so everything showing them updates in place:"),
            new GuideCode(MapperlyFacts.ProfileSection)
        ],
        new("assign", "An edit dialog does brand = brandToShow, with the row from the list. What goes wrong?",
        [
            new("row", "The list's row changes as the user types, even if they cancel", true, "Both are one object; brandToShow.Patch(brand) copies the values into the form's own."),
            new("nothing", "Nothing: it holds the same values", false, "It holds the same object, so editing the form edits the list."),
            new("version", "The save sends a stale Version", false, "The Version is the row's own; the trouble is the shared object.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Dtos, Json, Mappers, Project, Patch, Client];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Contact, "The client gets DTOs from Shared/Features, never entities; their attributes are the rules both sides check."),
        new(BitIconName.Code, "Every DTO, and every List<T> or PagedResponse<T> of it, gets a [JsonSerializable] line."),
        new(BitIconName.Switch, "Mapperly pairs members by name at build time; a name that doesn't match is skipped silently."),
        new(BitIconName.Filter, "Project() for lists, so paging is SQL; Map() for one object."),
        new(BitIconName.Edit, "Patch() onto the loaded entity; it copies every member, so send the whole DTO with its Version."),
        new(BitIconName.Devices3, "On the client, patch into the object a form is bound to; never swap it.")
    ];
}
