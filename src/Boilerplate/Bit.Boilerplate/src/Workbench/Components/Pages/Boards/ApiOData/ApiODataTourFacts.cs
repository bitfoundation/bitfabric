//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ApiOData;

/// <summary>
/// How the project's api controllers read and write data, stop by stop, read from the code each stop points at, in the
/// template's conditions of what each part describes.
/// </summary>
public static class ApiODataTourFacts
{
    public static readonly GuideStop Controllers = new("controllers", "Controllers", BitIconName.Code, "A controller: one base class and [AutoInject]",
        "Every api controller derives from AppControllerBase and asks for what it needs with [AutoInject].",
        [
            new GuideText("A controller is a `partial` class in `src/Server/Boilerplate.Server.Api/Features/<Feature>/`, next to its entities and its mapper. It derives from `AppControllerBase`, which already holds what almost every action needs:"),
            new GuideCode(ApiODataFacts.ControllerBase),
            new GuideList(
            [
                "`AppSettings`: the server's settings, `appsettings.json` bound to `ServerApiSettings`.",
                "`DbContext`: the app's `AppDbContext`, for this request.",
                "`Localizer`: the app's texts, `AppStrings`, in the user's language.",
                "`TimeProvider`: the current time; use it rather than `DateTimeOffset.Now`, so a test can set the clock.",
                //#if (multitenant == true)
                "`TenantProvider`: the tenant the request is for.",
                //#endif
            ]),
            new GuideText("`[AutoInject]`, from Bit.SourceGenerators, writes the constructor for you when you build: mark a field and it's filled from dependency injection. The fields of the base class come along, so a controller declares only what it adds, and nothing changes in it when the base gains one."),
            new GuideCode(ApiODataFacts.Header),
            new GuideText("Without it, each controller would repeat the base class's dependencies in its constructor and pass them on:"),
            new GuideCode(ApiODataFacts.ThreeWays),
            new GuideText("The route is `api/v{v:apiVersion}/[controller]/[action]`: the url holds the api's version, the controller's name without `Controller`, and the method's name. Every controller is `[ApiVersion(1)]`, so the addresses start with `api/v1/`. The version is read from that segment of the url, so `api/Category/Get`, without it, matches no route."),
            new GuideCode(ApiODataFacts.ApiVersioning)
        ],
        new("inject", "Your new controller needs HtmlSanitizer, and the DbContext. What do you write?",
        [
            new("one", "[AutoInject] private HtmlSanitizer htmlSanitizer = default!;", true, "DbContext comes from AppControllerBase already; you add only what this controller needs.", IsCode: true),
            new("both", "[AutoInject] for both HtmlSanitizer and AppDbContext", false, "DbContext is inherited; a second field holds the same context under another name."),
            new("ctor", "A constructor taking both, passed on to base(...)", false, "Then you also pass every dependency of AppControllerBase yourself, and again whenever it gains one.")
        ]));

    public static readonly GuideStop Reading = new("reading", "Read with IQueryable", BitIconName.Filter, "Read lists as IQueryable<DTO>",
        "Return the query, not the rows: [EnableQuery] adds what the client asks for, and the database does the work.",
        [
            new GuideCode(ApiODataFacts.Get),
            new GuideText($"A list action returns `IQueryable<DTO>`, built with the mapper's `Project()` (the DTOs and Mapperly board). `[EnableQuery]` reads the OData options in the request's url and adds them to that query before it runs, so one action serves every filter, sort and page the {ApiODataFacts.ListName} screen needs, with no new endpoint for each."),
            new GuideVisual(ApiODataVisuals.Query),
            new GuideTable(["Option", "What it does here"],
            [
                ["`$filter`", "keeps the rows a condition matches"],
                ["`$orderby`", "sorts, by one member or several"],
                ["`$top`", "returns at most n rows; 100 at most"],
                ["`$skip`", "skips n rows, to page; sort with `$orderby` too"],
                ["`$select`", "returns only some members"],
                ["`$expand`", "includes a related object or list, only on a DTO member that is itself one"],
                ["`$search`", "accepted and ignored: nothing applies it, though `ODataQuery` can send it; a search takes a parameter of its own"],
                ["`$count`", "not supported: the answer stays a plain array; use PagedResponse (stop 4)"]
            ]),
            new GuideCode(ApiODataFacts.EnableQueryFeatures),
            new GuideList(
                "`maxTopValue: 100`: a request for more than 100 rows gets 400 Bad Request, not 100 rows. Ask for pages.",
                "`$skip` without `$orderby` pages through rows in no set order, so a row can show on two pages or none. Always sort when you page.",
                "`[EnableQuery(PageSize = 100)]` caps an answer the other way: a request without `$top` gets at most 100 rows. The Sales module's public `ProductViewController`, which is `[AllowAnonymous]`, uses it."),
            new GuideTable(["Request", "Returns"], [.. ApiODataFacts.Examples.Select(example => new[] { $"`{example.Request}`", example.Means })]),
            new GuideText("See it live: the demo's [admin panel](https://adminpanel.bitfabric.co/categories) filters, sorts and pages its categories this way, and the sales demo's public product api answers [the second page of products by name](https://sales.bitfabric.co/api/v1/ProductView/Get?$top=10&$skip=10&$orderby=Name) with no sign-in.")
        ],
        new("top", "A client asks an [EnableQuery] list for $top=500. What does it get?",
        [
            new("400", "400 Bad Request: the limit is 100", true, "EnableQueryFeatures(maxTopValue: 100) rejects a larger $top; it never trims it."),
            new("100", "The first 100 rows", false, "That's what [EnableQuery(PageSize = 100)] does to a request with no $top; a $top over maxTopValue is refused."),
            new("500", "500 rows", false, "The project caps $top at 100, so one request can't read a whole table.")
        ]));

    public static readonly GuideStop Fast = new("fast", "Why it's fast", BitIconName.Rocket, "The database does the work",
        "Filtering, sorting, paging and choosing columns all become one SQL query; only the page leaves the database.",
        [
            new GuideText("Nothing runs until the query is read. By then `Project()` and the client's options are one expression, and EF Core turns all of it into one SQL statement:"),
            new GuideCode(ApiODataFacts.Sql),
            new GuideList(
                "Only the page's rows come back: 10 DTOs in memory, not the table filtered in C#.",
                "Only the DTO's columns are read, never whole entities; a related name is a join, in the same statement.",
                "The network carries one page, however large the table grows."),
            new GuideVisual(ApiODataVisuals.Fast),
            new GuideText("Memory and traffic stay the same on page 1 and on page 1,000 of a million rows. The database still steps over the rows it skips, so a very deep page costs it more than the first; an index on what you sort by keeps that cheap."),
            new GuideCallout(true, "Read the rows and you lose all of it", "`ToListAsync()`, `ToArrayAsync()` or a `foreach` before you return reads every row into memory; the options then run in C# on all of them. Return the `IQueryable` itself.")
        ],
        new("tolist", "A teammate returns (await DbContext.Products.ToListAsync()).Select(p => p.Map()).AsQueryable() from an [EnableQuery] Get. Pages still come back. What's wrong?",
        [
            new("all", "Each request reads every row and column, then pages in memory", true, "The query ran at ToListAsync; $filter, $orderby, $top and $skip only sort through what it already read.", IsCode: false),
            new("nothing", "Nothing: OData still pages it", false, "It pages the list in memory, after the whole table crossed from the database."),
            new("throws", "OData throws: it needs EF Core's IQueryable", false, "OData works on any IQueryable, in memory too; that's why it looks fine until the table grows.")
        ]));

    public static readonly GuideStop Paged = new("paged", "PagedResponse", BitIconName.Table, "PagedResponse: a page and the total",
        "A grid needs the rows of its page and how many there are in all; PagedResponse<T> carries both.",
        [
            new GuideText("Without the total, the client can't show how many pages there are, whether there is a next one, or \"10 of 250\". `$count` doesn't give it here (stop 2), so a list a grid pages gets a second action:"),
            new GuideCode(ApiODataFacts.PagedResponse),
            new GuideCode(ApiODataFacts.Paged),
            new GuideVisual(ApiODataVisuals.Paged),
            new GuideText(ApiODataFacts.PagedNote),
            new GuideList(
                "It takes `ODataQueryOptions<DTO>` and applies the options itself, rather than `[EnableQuery]`.",
                "It applies `$filter` and `$orderby` and holds `$top` and `$skip` back, counts, then pages: count after paging and the total is the page's size.",
                "These actions take `$filter`, `$orderby`, `$top` and `$skip` only: `$select` and `$expand` turn the rows into wrappers the cast to `IQueryable<DTO>` fails on, and nothing applies `$search`. The OpenAPI document lists just those four for them.",
                "`SkipIf` and `TakeIf`, the project's LINQ extensions in `src/Shared/Infrastructure/Extensions/LinqExtensions.cs`, apply `Skip` and `Take` only when the client sent them, so a request with no `$top`, like an export, gets every row."),
            new GuideCallout(true, "The 100-row cap doesn't apply here", "Only `[EnableQuery]` checks `maxTopValue`. These actions take any `$top`, or none, which is what lets an export read every row. Where a list must stay bounded, check `odataQuery.Top` yourself, or call `odataQuery.Validate(...)` with a `MaxTop`.")
        ],
        new("order", "A paged action counts after it applies $skip and $top. What does the grid show?",
        [
            new("one", "One page at most: the total is never more than the page", true, "LongCountAsync counted the page, so the grid thinks it has all the rows."),
            new("right", "The right total: SQL counts the whole table anyway", false, "SQL counts what the query selects, and that's the page now."),
            new("error", "An error: you can't count a paged query", false, "It counts fine; it counts the wrong thing.")
        ]));

    public static readonly GuideStop Interface = new("interface", "Shared interface", BitIconName.Link, "One interface, called like a local method",
        "The client calls the api through an interface in Shared that the server's controller implements; the HTTP code is generated.",
        [
            new GuideVisual(ApiODataVisuals.Proxy),
            new GuideText("The interface lives in `src/Shared/Features/<Feature>/`, which both sides reference. It derives from `IAppController`, and the client injects it like any service; Bit.SourceGenerators writes the HttpClient code behind it when you build."),
            new GuideCode(ApiODataFacts.Interface),
            new GuideCode(ApiODataFacts.Implementation),
            new GuideTable(["Convention", "Means"],
            [
                ["`[Route]` on the interface", "the address; `GetCurrentUser` on `IUserController` calls `api/v1/User/GetCurrentUser`, and any other route works"],
                ["`[HttpGet]`, `[HttpPost]`, `[HttpPut]`, `[HttpDelete]`, `[HttpPatch]`", "the HTTP method, with a route template such as `{id}/{version}`"],
                ["a parameter named in the route", "fills its `{name}`; templates follow RFC 6570, so `{?name}` puts it in the query string"],
                ["a complex parameter", "sent as JSON in the body"],
                ["`CancellationToken`", "cancels the request; it's never sent"],
                ["`[AuthorizedApi]`", "the client checks the access token's expiry first and refreshes it before calling, saving a 401 round trip; the server decides access either way (stop 7)"]
            ]),
            new GuideText(ApiODataFacts.InterfaceNote),
            new GuideText("The generator still writes the HTTP call for such a method; the default body only satisfies the compiler, and never runs on the client."),
            new GuideCallout(false, "A server-only parameter? Add => default!", "When the server's method has what the client can't send or doesn't have, such as `ODataQueryOptions`, `IFormFile` or an `ActionResult`, declare the client's version in the interface with `=> default!`. The default body satisfies the compiler; the controller keeps its own signature."),
            new GuideList(
                "Implementing the interface on the server is optional, and isn't possible for a minimal API; when the controller does implement it, the compiler checks that every method the client sees exists.",
                "Renaming a method renames every call; no url is typed by hand, as in `HttpClient.GetAsync(\"/api/...\")`.",
                "An `IAppController` keeps what it read while the page was pre-rendered, so you never handle `PersistentComponentState` for it."),
            new GuideText("The same interface calls a minimal API, or a server that isn't yours. `[ExternalApi]` with an absolute `[Route]` makes the client's message handlers skip it: no access token, no `X-Origin` header, no translation of its errors into the app's exceptions."),
            new GuideCode(ApiODataFacts.ExternalApi),
            new GuideCode(ApiODataFacts.MinimalApi),
            new GuideText($"`{ApiODataFacts.FeaturesReadmeFile}` has the rest of the pattern.")
        ],
        new("default", "Your server's GetBrands takes ODataQueryOptions<BrandDto>, and the build fails on the controller implementing IBrandController. What do you change?",
        [
            new("default", "Declare GetBrands(CancellationToken) in the interface with => default!", true, "The default body stands in for the method the controller declares differently; calls still go to the server.", IsCode: false),
            new("add", "Add ODataQueryOptions<BrandDto> to the interface's method", false, "Shared and the client don't reference OData, and the client never builds one: it sends the options in the url."),
            new("drop", "Stop implementing IBrandController in the controller", false, "It builds, but the compiler no longer checks that client and server agree.")
        ]));

    public static readonly GuideStop Client = new("client", "ODataQuery", BitIconName.Search, "ODataQuery: build the options on the client",
        "Fill an ODataQuery, hand its string to WithQuery, and call the method: the options travel in the url.",
        [
            new GuideCode(ApiODataFacts.ODataQuery),
            new GuideText("`ToString()` writes the options as a query string, escaping each value once, and the implicit conversion lets you pass the query wherever a string goes. `WithQuery` returns a copy of the api client that adds that query string to its next call:"),
            new GuideCode(ApiODataFacts.ClientLoad),
            new GuideList(
                "The grid gives the page as `Take` and `Skip` and its sorts and filters by column; they become `$top`, `$skip`, `$orderby` and `$filter`.",
                "`Top` is null when the grid exports to CSV or Excel, so the server returns every matching row.",
                "The answer is a `PagedResponse`: its `Items` fill the page and its `TotalCount` tells the grid how many there are."),
            new GuideCallout(true, "Double every quote in a value", "A value inside an OData string literal must have its `'` doubled: `.Replace(\"'\", \"''\")`. Otherwise a name like O'Brien ends the literal early and the request fails to parse."),
            new GuideCallout(true, "Combine filters with AndFilter and OrFilter", "OData binds `and` tighter than `or`: appending ` and X` to `A or B` gives `A or (B and X)`, and the server quietly returns more rows than you meant. `AndFilter` and `OrFilter` put each side in parentheses.")
        ],
        new("quote", "Users can filter the grid by name, and searching for O'Brien makes the request fail. Why?",
        [
            new("quote", "The ' wasn't doubled, so it ended the filter's string literal", true, "Every value inside '...' in a $filter needs .Replace(\"'\", \"''\")."),
            new("unsupported", "OData can't filter on text with an apostrophe", false, "It can, once the quote is doubled to ''."),
            new("tolower", "tolower() fails on punctuation", false, "tolower only lowers letters; the literal broke before it ran.")
        ]));

    public static readonly GuideStop Security = new("security", "Security", BitIconName.Shield, "The client can only narrow what the server allows",
        "Who may call is decided before the action runs, and which rows they get is decided inside it; OData only narrows from there.",
        [
            new GuideVisual(ApiODataVisuals.Security),
            new GuideText("Every controller action requires a signed-in user, because the app maps them all with `RequireAuthorization()`; `[AllowAnonymous]` marks the exceptions, such as `IdentityController`'s sign-in. `CacheOutput` there caches only the actions marked `[AppResponseCache]` (the Response Caching guide, `.docs/14- Response Caching System.md`). Policies on the controller narrow it further:"),
            new GuideCode(ApiODataFacts.RequireAuthorization),
            new GuideCode(ApiODataFacts.Policies),
            new GuideList(
                "`PRIVILEGED_ACCESS`: a privileged session; each user may hold only a few at once (3 by default).",
                "A feature, such as the one on this controller: the user's roles must grant it.",
                //#if (multitenant == true)
                "`TENANT_SELECTED`: the access token names a tenant.",
                //#endif
                "`ELEVATED_ACCESS` on a harmful action, like a delete: a few minutes after a 6-digit code, or after a two-factor sign-in."),
            new GuideText("Authorization says who may call an action, not which rows they may see. Rows a user may see are decided in the action, before the query is returned: whatever `$filter` the client sends is added to that `Where`, so it can narrow the rows, never widen them. The user's own sessions:"),
            new GuideCode(ApiODataFacts.UserSessions),
            //#if (multitenant == true)
            new GuideText("For every tenant-aware entity, `AppDbContext` adds the tenant to each query on its own, so a client can't reach another tenant's rows however it filters:"),
            new GuideCode(ApiODataFacts.TenantQueryFilter),
            //#endif
            new GuideList(
                "A client can't get rows the action leaves out, call an action its policies refuse, or ask an `[EnableQuery]` action for more than 100 rows.",
                "The options are translated to parameterized SQL by EF Core, so a `$filter` can't inject SQL.",
                "An option on a member the DTO doesn't have is refused with 400, so a client only reaches what the DTO already shows.")
        ],
        new("scope", "A teammate adds an [EnableQuery] GetOrders that returns every order, and the client sends $filter=UserId eq <me>. What's wrong?",
        [
            new("scope", "Anyone can drop the filter and read everyone's orders: filter by User.GetUserId() in the action", true, "The client's options only narrow what the action returns; the action decides whose rows those are."),
            new("ok", "Nothing: the controller has [Authorize]", false, "[Authorize] says who may call GetOrders, not which orders they get."),
            new("sql", "It risks SQL injection through $filter", false, "EF Core parameterizes the options; the gap is the rows the action hands over.")
        ]));

    public static readonly GuideStop Writes = new("writes", "Writing data", BitIconName.Edit, "Writing: one action per change, an exception per failure",
        "Creating, updating and deleting are plain actions; a rule that fails throws an exception the client shows.",
        [
            new GuideText(ApiODataFacts.WritesNote),
            new GuideText(ApiODataFacts.ReadOneIntro),
            new GuideCode(ApiODataFacts.ReadOne),
            new GuideCode(ApiODataFacts.Create),
            //#if (module == "Admin")
            new GuideCode(ApiODataFacts.Update),
            new GuideText("`Patch` writes the client's `Version` onto the entity, so a save over someone else's change fails with a conflict (the DTOs and Mapperly board). A delete matches the `Version` in its `WHERE` and deletes in one round trip; nothing deleted is answered as not found."),
            new GuideCode(ApiODataFacts.Delete),
            //#endif
            new GuideText(ApiODataFacts.SanitizeNote),
            //#if (module == "Admin")
            new GuideCode(ApiODataFacts.Sanitize),
            //#endif
            new GuideTable(["Throw", "When", "The client"],
            [
                ["`ResourceNotFoundException`", "the row isn't there, or isn't the user's", "404, with the message"],
                ["`BadRequestException`", "a rule of the business the request breaks", "400, with the message"],
                ["`ResourceValidationException`", "a value the form must fix", "shows each message under its field, by the member's name; with none, above the form"],
                ["`ConflictException`", "an update finds the row saved by someone else since it was read", "409, so the user reloads"]
            ]),
            //#if (signalR == true)
            new GuideText("Where a change shows on other screens, the action then tells them over SignalR, as the dashboard's data does. The Messaging guide (`.docs/22- Messaging.md`) has it."),
            //#endif
            new GuideText("Actions take a `CancellationToken` and hand it to every call that accepts one, so a request the user leaves stops its work.")
        ],
        new("field", "Create finds the name already taken. How does the message end up under the form's Name field?",
        [
            new("rve", "throw new ResourceValidationException((nameof(Dto.Name), [message]))", true, "The member's name tells the client's form which field the message belongs to.", IsCode: true),
            new("bre", "throw new BadRequestException(message)", false, "That's a message for the whole request; the form can't tell it's the name's."),
            new("null", "return null and let the client check", false, "The client can't tell why, and any other caller saves nothing without a word.")
        ]));

    public static readonly GuideStop Architecture = new("architecture", "Your architecture", BitIconName.Org, "The backend's shape is yours",
        "Controllers that use the DbContext directly are a simple start, not a rule; structure the backend the way your project needs.",
        [
            new GuideText("The backend is kept simple on purpose, so you can start quickly: a feature's controller reads and writes through `DbContext` itself. It isn't the one right way, and the template doesn't depend on it."),
            new GuideList(
                "Layers (presentation, business, data), CQRS, onion or clean architecture, vertical slices, Domain-Driven Design: any of them fits.",
                "Which one depends on the project: a small product and an enterprise system, a read-heavy and a write-heavy one, and the team's size and habits all want different things.",
                "The template's real architectural value is on the frontend: a complete, production-ready architecture for cross-platform Blazor apps, where .NET has fewer settled patterns."),
            new GuideText("The backend is still far from bare: ASP.NET Core Identity with JWT access and refresh tokens, AI with semantic search and a chatbot, response caching, Hangfire jobs, SignalR, OData, health checks, OpenTelemetry, push notifications, localization and more, each in its options.")
        ],
        new("cqrs", "Your team wants CQRS with a mediator for the backend. What does the template expect?",
        [
            new("go", "Go ahead: controllers on DbContext are a starting point, not a requirement", true, "Nothing else in the template relies on the backend's shape."),
            new("keep", "Keep controllers on DbContext, or the template's features break", false, "The features are services and endpoints; how you organize your own code is up to you."),
            new("client", "Change the client's architecture to match", false, "The frontend's architecture is the part to keep; it talks to the api, not to how the server is organized.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Controllers, Reading, Fast, Paged, Interface, Client, Security, Writes, Architecture];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Code, "Controllers derive from AppControllerBase and declare only what they add with [AutoInject]; routes start with api/v1/."),
        new(BitIconName.Filter, "Lists return IQueryable<DTO> with [EnableQuery]: $filter, $orderby, $top (at most 100), $skip, $select."),
        new(BitIconName.Rocket, "Return the query, never its rows: the options become one SQL query and only the page is read."),
        new(BitIconName.Table, "A grid's list returns PagedResponse<T>: filter and sort, count, then page."),
        new(BitIconName.Link, "The client calls a Shared interface; a server-only parameter gets => default! there."),
        new(BitIconName.Search, "ODataQuery builds the options; double every ' and combine filters with AndFilter."),
        new(BitIconName.Shield, "Policies decide who calls; the action's Where decides which rows; the client only narrows them."),
        new(BitIconName.Edit, "Writes throw ResourceNotFound, BadRequest, ResourceValidation or Conflict exceptions the client shows."),
        new(BitIconName.Org, "The backend's architecture is yours to choose.")
    ];
}
