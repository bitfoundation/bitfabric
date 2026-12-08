namespace Boilerplate.Workbench.Components.Pages.Boards.ServiceRegistration;

/// <summary>
/// Where the project registers its services and with which lifetime, stop by stop, read from the code each stop points at,
/// in the template's conditions of what each part describes.
/// </summary>
public static class ServiceRegistrationTourFacts
{
    public static readonly GuideStop Layers = new("layers", "Layers", BitIconName.Stack, "Layers: where a service is registered",
        "Where you register a service decides which apps can inject it.",
        [
            new GuideText("The project builds several apps from one codebase: the web app in the browser and on the server, the MAUI app on Android, iOS, macOS and Windows, the Linux app, which builds the MAUI app's code, the Windows Forms app, and the api server. None of them lists all its services itself. Registrations live in extension methods, one per layer, and each app calls its own layer, which calls the layer below it. A service registered low down reaches every app above it; one registered in an app's own file reaches that app only."),
            new GuideTable(["Layer", "Method", "In", "Reaches"],
            [
                ["Shared", "`AddSharedProjectServices`", "`ISharedServiceCollectionExtensions.cs`", "every app and both servers"],
                ["Client.Core", "`AddClientCoreProjectServices`", "`IClientCoreServiceCollectionExtensions.cs`", "every client app: the browser, the server while it prerenders or runs Blazor Server, MAUI, Linux and Windows Forms"],
                ["Server.Shared", "`builder.AddServerSharedServices`", "`WebApplicationBuilderExtensions.cs`", "both servers, Server.Api and Server.Web"],
                ["Each app", "its own", "`Program.Services.cs`; MAUI's is `MauiProgram.Services.cs`", "that app only"],
                ["MAUI's platforms", "`AddClientMauiProject<Platform>Services`", "`Platforms/<Platform>/Extensions`; Linux's is Client.Linux's `AddClientLinuxProjectServices`", "one platform's build of the MAUI app"]
            ]),
            new GuideText("Each layer's file sits in its project's `Infrastructure/Extensions` folder; the full paths are at the foot of the board."),
            new GuideList(
                "Each project registers only what it needs: the api server never gets the theme service, and the browser never gets the database.",
                "An app can bring its own implementation of a shared interface (stop 4).",
                "What every app needs is registered once, at the lowest layer that reaches all of them."),
            new GuideText("The methods are C# 14 extension members: an `extension(IServiceCollection services)` block in a static class, in the `Microsoft.Extensions.DependencyInjection` namespace, so `services.AddClientCoreProjectServices(configuration)` needs no `using` wherever `IServiceCollection` is.")
        ],
        new("theme", "A new service reads the user's theme preference. Every client app needs it, prerendering too. Where do you register it?",
        [
            new("core", "In AddClientCoreProjectServices", true, "It reaches the browser, the server's prerendering and Blazor Server, MAUI, Linux and Windows Forms, and not the api."),
            new("shared", "In AddSharedProjectServices", false, "That reaches the api server too, which has no use for it. Shared is for what both sides need, like the authorization policies."),
            new("web", "In Client.Web's Program.Services.cs", false, "MAUI and Windows Forms never call it, so their pages couldn't inject it."),
            new("each", "In each app's Program.Services.cs", false, "It would work, as copies in Client.Web, MAUI and Windows Forms to keep in step; Client.Core is the one place they all call.")
        ]));

    public static readonly GuideStop Chains = new("chains", "Each app", BitIconName.Flow, "Each app's chain",
        "Every app starts its own chain of calls; follow one to see what it gets.",
        [
            new GuideVisual(ServiceRegistrationVisuals.Chain),
            new GuideText("Client.Web's `Program.Services.cs` holds two methods, and the difference matters. `ConfigureServices` runs only in the browser: the HttpClient, exception handler and prerendered state there are the browser's. `AddClientWebProjectServices` is what the browser and Server.Web share, so a web service a page needs while it prerenders belongs there."),
            new GuideCode(ServiceRegistrationFacts.ClientWebServices),
            new GuideText(ServiceRegistrationFacts.ServerWebNote),
            new GuideTable(ServiceRegistrationFacts.MatrixHead, ServiceRegistrationFacts.Matrix),
            new GuideText("Some chains reach Shared twice, the api's through its `Program.cs` and through `AddServerSharedServices`. That's harmless: the same registrations again, and for each service the last one is what's injected (stop 4).")
        ],
        new("prerender", "You register a service in Client.Web's ConfigureServices. It works in the browser, but a page that injects it fails while the server prerenders it. Why?",
        [
            new("browser", "ConfigureServices runs only in the browser; Server.Web calls AddClientWebProjectServices", true, "Move it into AddClientWebProjectServices, or lower, so both the browser and Server.Web register it."),
            new("singleton", "It has to be a singleton to work while prerendering", false, "The lifetime isn't the problem: the server never registered it at all."),
            new("noinject", "Prerendering can't inject services", false, "It injects everything the server registered; Server.Web runs the client's chain through AddClientWebProjectServices.")
        ]));

    public static readonly GuideStop Bottom = new("bottom", "Shared and Core", BitIconName.Database, "What the lowest layers hold",
        "Shared holds what the server and the client must agree on; Client.Core what every client needs.",
        [
            new GuideText("`AddSharedProjectServices` registers what both sides use: the settings every app reads, `TimeProvider` (inject it rather than read `DateTimeOffset.Now`, so a test can move time), the JSON options of the project's serializer contexts, localization, the memory cache, and the authorization policies."),
            new GuideCode(ServiceRegistrationFacts.SharedServices),
            new GuideList(
                "Settings take three lines in every layer: `AddOptions<T>().Bind(configuration).ValidateOnStart()` reads them, a validator stops the app at startup when one is missing or wrong, and `AddSingleton(sp => ...Value)` lets a class inject `SharedSettings` itself instead of `IOptions<SharedSettings>`. Client.Core, Client.Web, MAUI, Windows Forms and the servers do the same for their own settings class; the Configuration guide has the rest.",
                "`TryAddSingleton` adds only when nothing registered the type yet, so a project that registers its own `JsonSerializerOptions` first keeps it."),
            new GuideText("`ConfigureAuthorizationCore` defines the policies in Shared, so `[Authorize(Policy = ...)]` on the api and `AuthorizeView` on a page read the same ones."),
            new GuideCode(ServiceRegistrationFacts.Policies),
            new GuideText("`AddClientCoreProjectServices` calls the Shared layer first, then adds what every client needs: the theme, the culture, the HttpClient's handlers, the typed api clients, Butil's browser services and the sessioned services of stop 5. Where an app needs its own version, Client.Core registers a default the app replaces."),
            new GuideCode(ServiceRegistrationFacts.ClientCoreServices)
        ],
        new("policy", "You add a policy, CanExport, for [Authorize] on an api and AuthorizeView on a page. Where do you define it?",
        [
            new("shared", "In ConfigureAuthorizationCore, in Shared", true, "Both the api and the client read their policies from there."),
            new("identity", "In the api's AddIdentity", false, "Then the api knows it and the page's AuthorizeView fails: the client never registered it."),
            new("core", "In AddClientCoreProjectServices", false, "Then the page knows it and the api's [Authorize] fails: the api doesn't run Client.Core.")
        ]));

    public static readonly GuideStop Platforms = new("platforms", "Per app", BitIconName.Devices3, "One interface, an implementation per app",
        "Pages inject an interface; each app registers its own implementation, and the last registration wins.",
        [
            new GuideText("When each platform does a thing its own way, the project defines an interface in Shared or in `Client.Core/Infrastructure/Services/Contracts`, writes an implementation in each app's project, and registers it in that app's file. A page injects the interface and runs the same on every app."),
            new GuideText(ServiceRegistrationFacts.PlatformExampleNote),
            new GuideTable(["App", "Implementation", "Registered in"], ServiceRegistrationFacts.PlatformExample),
            new GuideText("Often Client.Core registers a default that most apps keep, and an app that needs another replaces it. When one service is injected, the container gives its last registration; each app's file calls `AddClientCoreProjectServices` first and registers its own after, so its own wins."),
            new GuideCode(ServiceRegistrationFacts.CoreDefault),
            new GuideCode(ServiceRegistrationFacts.MauiOverride),
            new GuideText("MAUI's per platform method is the last call of its `ConfigureServices`, so a platform's registration wins over MAUI's own and Client.Core's. In the Linux app, `AddClientLinuxProjectServices` takes that place."),
            new GuideText("Server.Web's `AddBlazor` runs after everything else, so on the server the HttpClient, the exception handler and `IAuthTokenProvider` are the server's own:"),
            new GuideCode(ServiceRegistrationFacts.ServerWebOverride),
            new GuideText("The tests replace services the same way, registering their own after the app's:"),
            new GuideCode(ServiceRegistrationFacts.TestOverride),
            new GuideList(
                "The lifetime can differ per app too: `IStorageService` is scoped on the web and a singleton in MAUI, Linux and Windows Forms.",
                "`TryAdd...` is the opposite: it keeps the first registration and adds nothing.",
                "To have every registration instead of the last, inject `IEnumerable<T>`: the api registers several `IPersonalDataSource` and `UserErasureService` reads them all.")
        ],
        new("order", "In MauiProgram.Services.cs you register your own IExternalNavigationService before the call to AddClientCoreProjectServices. The app still uses the default one. Why?",
        [
            new("last", "Client.Core registers its default after yours, and the last registration wins", true, "Register yours after the call, as the file already does for its own."),
            new("singleton", "MAUI services must be singletons", false, "The MAUI app registers both scoped and singleton services; the order is what decides."),
            new("project", "The interface must be declared in the MAUI project", false, "It is in Client.Core so every app and page can use it; each app only implements it.")
        ]));

    public static readonly GuideStop Sessioned = new("sessioned", "AddSessioned", BitIconName.People, "AddSessioned: one per user's app",
        "A service that holds one user's state is a singleton in the hybrid apps and scoped on the web.",
        [
            new GuideText("Some services keep state for one user's app: their messages, their sign-in, what they're shown. Each must be unique to that app, but what \"one app\" means for the container differs by where it runs:"),
            new GuideList(
                "Blazor Server, and prerendering, run every user's app on one server, with a scope for each. A singleton there is shared by every user, so these services must be scoped.",
                "Blazor WebAssembly has one scope for the app, so scoped or singleton makes no difference.",
                "MAUI, Linux and Windows Forms have two: the native app's and the WebView's. A scoped service there gives each its own copy, so they must be singletons, shared by both."),
            new GuideVisual(ServiceRegistrationVisuals.Scopes),
            new GuideText("`AddSessioned` picks for you: a singleton in Blazor Hybrid (`AppPlatform.IsBlazorHybrid` is true in MAUI, Linux and Windows Forms), scoped everywhere else."),
            new GuideCode(ServiceRegistrationFacts.AddSessioned),
            new GuideText("Here is why the hybrid apps need one copy. The MAUI app's native code subscribes to the pages' messages to put the page's title on the window; it resolves `PubSubService` from the app's container, while the pages resolve it from the WebView's scope. As a singleton, both get the same one. Windows Forms does the same in its `Program.cs`."),
            new GuideCode(ServiceRegistrationFacts.NativeListens),
            new GuideText("Client.Core registers these as sessioned:"),
            new GuideList(ServiceRegistrationFacts.Sessioned),
            new GuideText("`AddSessioned` is `internal` to Client.Core, the one layer whose code runs both on the web and in the hybrid apps. An app's own file already knows where it runs: Client.Web's registers such a service scoped (the browser and Server.Web), MAUI's and Windows Forms' as a singleton. Client.Web replaces the sessioned `AccountPinCipher` with `services.AddScoped<AccountPinCipher, WebAccountPinCipher>()`, and MAUI the sessioned `ILocalHttpServer` with `services.AddSingleton<ILocalHttpServer, MauiLocalHttpServer>()`."),
            new GuideCallout(true, "Never AddSingleton for one user's state", "It works in the browser and on a phone, then on the server every user shares one copy: one user's data and messages reach another."),
            new GuideText("bit BlazorUI's own services follow the same rule: Client.Core passes `trySingleton: AppPlatform.IsBlazorHybrid` to `AddBitBlazorUIExtrasServices`.")
        ],
        new("cart", "A CartService holds the user's cart, and you register it with AddSingleton. It works in the browser and on Android. What happens on the web in production?",
        [
            new("shared", "While the server prerenders, and in Blazor Server, every user shares one cart", true, "The server has one container for all its users; AddSessioned would make it scoped there."),
            new("fine", "Nothing: each browser has its own copy", false, "Only in WebAssembly. The pages the server renders share the server's singletons."),
            new("throws", "The app fails to start", false, "Nothing checks a lifetime; it starts and mixes users up quietly.")
        ]));

    public static readonly GuideStop AddOne = new("add", "Add a service", BitIconName.Add, "Add a service, worked once",
        "A service of the project's own, from its class to the component that uses it.",
        [
            new GuideText("`StatusPageService` reads the app's status page and remembers what it found, so the notice that shows it can be rebuilt (with a new culture, say) without asking again. Every client app shows the notice."),
            new GuideText("Step 1, the class. A plain class, its dependencies in its primary constructor. It keeps `LastCheckedAt` and `LastNotice`: state of this user's app."),
            new GuideCode(ServiceRegistrationFacts.NewService),
            new GuideText("Step 2, the registration. Every client app shows the notice, so it goes in Client.Core. It holds one user's state, so it's sessioned: a singleton would share one user's notice with every user on the server."),
            new GuideCode(ServiceRegistrationFacts.NewServiceRegistered),
            new GuideText("Step 3, the component. A component takes it with `[AutoInject]`, which the project's source generator turns into an injected member, so a component never writes `[Inject]` or a constructor."),
            new GuideCode(ServiceRegistrationFacts.NewServiceUsed),
            new GuideText("Your turn: for a new service, answer three things, in this order."),
            new GuideTable(["Ask", "Then"],
            [
                ["Which apps need it?", "The lowest layer that reaches all of them (stop 1), or one app's own file."],
                ["Does it hold one user's state?", "`AddSessioned`."],
                ["Otherwise", "`AddScoped`; `AddSingleton` only when it holds nothing per user and needs no scoped service, like `TimeProvider`; `AddTransient` for a new one each time it's injected, like `IPrerenderStateService`."],
                ["Only one app needs it, and it holds one user's state?", "In that app's file, `AddScoped` on the web, `AddSingleton` in MAUI or Windows Forms: `AddSessioned` is Client.Core's alone."]
            ]),
            new GuideText("A class that isn't a component takes its services through its constructor, as `StatusPageService` does, or with `[AutoInject]` when the class is `partial`, as `ElevatedAccessService` does.")
        ],
        new("compare", "Every client app gets a ProductCompareService that remembers which products the user picked to compare, across pages. Which line, and where?",
        [
            new("sessioned", "services.AddSessioned<ProductCompareService>(); in AddClientCoreProjectServices", true, "Every client app reaches Client.Core, and the picks are one user's.", IsCode: true),
            new("singleton", "services.AddSingleton<ProductCompareService>(); in AddClientCoreProjectServices", false, "On the server, every user would compare the same products.", IsCode: true),
            new("web", "services.AddScoped<ProductCompareService>(); in AddClientWebProjectServices", false, "MAUI and Windows Forms never call it, and scoped there would give the native part and the pages two copies.", IsCode: true)
        ]));

    public static readonly GuideStop Owned = new("owned", "Owned services", BitIconName.Delete, "Owned services: gone with the component",
        "A service that holds a resource for one page is taken from ScopedServices, so it's disposed with the page.",
        [
            new GuideText("A service injected into a component lives as long as the app's scope: in Blazor Server until the user closes the tab or the connection is lost, in WebAssembly and the hybrid apps until the tab or the app is closed. That suits most services. One that holds a resource for a page, like a timer, an event subscription or a native handler, should go when the page goes."),
            new GuideText("`AppComponentBase`, the base of the project's components and pages, derives from Blazor's `OwningComponentBase`. Its `ScopedServices` is a scope of the component's own, disposed with the component, and with it every scoped service resolved from it."),
            new GuideCode(ServiceRegistrationFacts.OwningBase),
            new GuideText("The todo page binds Ctrl+F to its search box with Butil's `Keyboard`, a scoped service. Taken from `ScopedServices`, it's disposed with the page, and its shortcut with it. `field ??=` resolves it the first time it's read, not when the page is built."),
            new GuideCode(ServiceRegistrationFacts.Owned),
            new GuideText("Rather than taking it with `[AutoInject]` and disposing it yourself:"),
            new GuideCode(ServiceRegistrationFacts.OwnedByHand),
            new GuideText("`ScopedServices.GetService<T>()` returns null for a service the app didn't register: `AppJsBridge` asks for the Android app's WebOTP service this way."),
            new GuideCode(ServiceRegistrationFacts.Optional),
            new GuideText("Only a scoped service gets a copy of the component's own. A singleton comes back as it is, and isn't disposed with the component; a transient one is new either way, and the component's scope disposes it too."),
            new GuideCallout(true, "Never a sessioned service from ScopedServices", "On the web it would be a new, empty copy, not the user's: `PubSubService`, `AuthManager` and the rest of stop 5 are taken with `[AutoInject]`.")
        ],
        new("keyboard", "A page takes Keyboard with [AutoInject] and adds Ctrl+F in OnAfterFirstRenderAsync, with no DisposeAsync. A user opens and leaves the page five times. What happens?",
        [
            new("pile", "Five Ctrl+F shortcuts stay registered, four of them for pages that are gone", true, "The Keyboard lives on with the app's scope; ScopedServices would have disposed it, and its shortcut, with each page."),
            new("disposed", "Nothing: Blazor disposes the Keyboard with the page", false, "Only what the component's own scope resolved is disposed with it; an injected service belongs to the app's scope."),
            new("replaced", "Each Add replaces the last one", false, "Each Add registers another shortcut and returns its own id.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Layers, Chains, Bottom, Platforms, Sessioned, AddOne, Owned];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Stack, "Register a service at the lowest layer that reaches every app that needs it: Shared, Client.Core, Server.Shared, an app's own file, a MAUI platform."),
        new(BitIconName.Flow, "Each app calls its own layer, which calls the one below; Client.Web's ConfigureServices is the browser's alone."),
        new(BitIconName.Database, "Shared holds what both sides agree on, the authorization policies included; Client.Core what every client needs."),
        new(BitIconName.Devices3, "Pages inject an interface; each app registers its implementation after Client.Core, and the last registration wins."),
        new(BitIconName.People, "One user's state is AddSessioned: a singleton in MAUI, Linux and Windows Forms, scoped on the web; never AddSingleton."),
        new(BitIconName.Add, "A new service: which apps need it, whether it holds one user's state, then AddSessioned, AddScoped or AddSingleton."),
        new(BitIconName.Delete, "A service that holds a page's resources comes from ScopedServices, and goes with the page.")
    ];
}
