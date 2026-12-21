//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorPages;

/// <summary>
/// How the project builds, routes, styles and links its pages, stop by stop, read from the code each stop points at, in the
/// template's conditions of what each part describes.
/// </summary>
public static class BlazorPagesTourFacts
{
    public static readonly GuideStop Files = new("files", "Three files", BitIconName.Page, "A page is three files",
        "Markup, code and styles side by side, under one name.",
        [
            new GuideText($"Every page and component of the project is a `.razor` file for its markup, a `.razor.cs` file for its code and a `.razor.scss` file for its styles, next to each other. The markup stays readable, the code is plain C# your IDE refactors, and the styles apply to this component only. `{BlazorPagesFacts.PageName}` is one:"),
            new GuideVisual(BlazorPagesVisuals.Files),
            new GuideCode(BlazorPagesFacts.Markup),
            new GuideList(
                "`@attribute [Route(...)]` gives the page its addresses, from `PageUrls` (stop 3); `[Authorize]` the policies a user needs to open it.",
                "`@inherits AppPageBase` gives it the project's lifecycle methods and services (stop 2).",
                "`AppPageData` sets its title in the header, the browser tab and its links' previews (stop 4).",
                $"Its UI is bit BlazorUI components, {BlazorPagesFacts.UsedComponents}, not plain HTML (stop 8), and each event handler goes through `WrapHandled`, which shows an exception to the user the way the app does instead of breaking the page."),
            new GuideCode(BlazorPagesFacts.Code),
            new GuideText("The code-behind is a `partial class` of the same name in the folder's namespace, so the compiler joins it to the class the markup becomes: the markup sees its private fields and methods, and you don't need a `@code` block. " + BlazorPagesFacts.CodeNotes),
            new GuideCode(BlazorPagesFacts.Styles),
            new GuideText("The styles import the project's breakpoints and theme tokens, then style only this page's own elements; `::deep` reaches the one a child component renders (stop 6).")
        ],
        new("partial", "You add OrdersPage.razor.cs and the build says OrdersPage already defines a member, or has two base classes. Why?",
        [
            new("partial", "The class in it isn't marked partial", true, "Without partial it's a second class of the same name; with it, the compiler joins it to the one the markup becomes."),
            new("code", "The markup needs a @code block that points at it", false, "There's nothing to point at: the same name and namespace join them once both are partial.", IsCode: true),
            new("name", "Code-behind files must be named OrdersPage.cs", false, "The file name doesn't matter to the compiler; the class's name, namespace and partial do.")
        ]));

    public static readonly GuideStop Base = new("base", "Base classes", BitIconName.Org, "AppComponentBase: safer lifecycle, services ready",
        "Every component inherits it, so its errors are handled and its services are already there.",
        [
            new GuideText("Each component's markup says `@inherits AppComponentBase`, and each page's `@inherits AppPageBase`, which builds on it. It seals Blazor's own lifecycle methods and calls the project's from inside a `try`: an exception while a page loads becomes the app's error message, logged with the component's name, instead of tearing the page down through the error boundary."),
            new GuideTable(["Blazor's", "Override instead", "Why"], BlazorPagesFacts.Lifecycle),
            new GuideCode(BlazorPagesFacts.LifecycleWrapper),
            new GuideText("An override calls `await base.OnInitAsync()` too, which costs nothing: the base classes' own are empty. `OnAfterRenderAsync` itself isn't sealed, but an exception in an override of it isn't caught."),
            new GuideText("It also brings the services almost every component needs, so you don't inject them yourself:"),
            new GuideTable(["Member", "For"], BlazorPagesFacts.Inherited),
            new GuideText("Anything else comes in through a field marked `[AutoInject]`, as the page's api client does in stop 1; a source generator writes the injection, for components and for every other class (the Dependency injection board, `/boards/dependency-injection`)."),
            new GuideCode(BlazorPagesFacts.CancellationToken),
            new GuideList(
            [
                "`CurrentCancellationToken` is cancelled when the component is disposed, as when the user leaves the page: pass it to every api call and long task, so their work stops with the page. `Abort()` cancels it on demand and starts a new one. The Cancellation and background jobs board (`/boards/background-jobs`) has the rest.",
                "`InPrerenderSession` is true while the server pre-renders the page, before it runs in the browser: skip what needs the device, like the browser's APIs.",
                "`WrapHandled(...)` wraps an event handler the same way the lifecycle methods are wrapped: `OnClick=\"WrapHandled(Save)\"`, not `OnClick=\"Save\"`. The Exceptions and error handling board (`/boards/error-handling`) has how errors are shown and logged.",
                //#if (brouter == true)
                "A page kept alive by bit Brouter (stop 3) isn't disposed when the user leaves it, so its token isn't cancelled while it is hidden.",
                //#endif
            ])
        ],
        new("sealed", "Your page loads its data in an override of OnInitializedAsync. What happens?",
        [
            new("compile", "It doesn't compile: AppComponentBase seals it", true, "Override OnInitAsync, which runs at the same moment inside the base class's try."),
            new("unhandled", "It runs, but an exception there breaks the page", false, "It never gets that far: the method is sealed, so the override doesn't compile."),
            new("twice", "It runs twice, once from each base class", false, "A sealed method can't be overridden at all; OnInitAsync is the one to use.")
        ]));

    public static readonly GuideStop Routes = new("routes", "Routes", BitIconName.Link, "Routes: PageUrls, never a typed path",
        "Every address is a constant in PageUrls; pages, links and menus read it from there.",
        [
            new GuideText("`PageUrls`, in `src/Shared`, holds the address of every page as a constant. The page's `[Route]` reads it, and so do every link, `NavigateTo` and menu item, so an address is written once: a typo doesn't compile, and moving a page is one change."),
            new GuideCode(BlazorPagesFacts.PageUrlsCode),
            new GuideList(
                $"`{BlazorPagesFacts.PageUrlsFile}` has the app's pages, each in the template's conditions its page has; `PageUrls.Identity.cs` the sign-in, sign-up and confirmation pages; `PageUrls.SettingsSections.cs` the sections of Settings, whose url is `{{Settings}}/{{section}}`; `PageUrls.Pages.cs` the code that reads their attributes.",
                "`[Description]` describes a page for machines: `GetPages()` lists the described ones for the public `/llms.txt`" +
                //#if (signalR == true)
                " and for the AI chatbot's `GetAppPages` tool" +
                //#endif
                ".",
                "`[NoIndex]` and `[NotInSitemap]` keep a page from search engines or the sitemap (stop 4)."),
            new GuideCallout(true, "A description is public", "`/llms.txt` serves the descriptions to anyone, signed in or not, whatever the page's policies. Describe nothing an anonymous reader shouldn't know."),
            new GuideText("Each page has two routes: its address, and the same address under a culture, `{culture?}` first, so `/about` and `/en-US/about` both open it. The app's own code navigates to the culture-less one; the server redirects a full page load of it to the culture's (the Localization board, `/boards/localization`)."),
            new GuideCode(BlazorPagesFacts.CultureCheck),
            new GuideText("Blazor's router has no regex constraints, so `{culture?}/about` also matches `/anything/about`: `AppPageBase` sends a first segment that isn't a supported culture to the not-found page."),
            new GuideText("To navigate, build the address from `PageUrls`, in code and in markup alike:"),
            new GuideCode(BlazorPagesFacts.NavigateInCode),
            new GuideCode(BlazorPagesFacts.NavigateInMarkup),
            new GuideText(BlazorPagesFacts.NavigateNote),
            //#if (brouter == true)
            new GuideText("The project routes with bit Brouter, a drop-in for Blazor's router: pages still declare `[Route]`, and `AppRoutes.razor` can mark a route `KeepAlive`, so leaving it hides the page instead of disposing it, and its grid's page, sorting and filters are there on the way back. `AppPageBase` gives every page Brouter's hooks, wrapped the same way as the lifecycle methods:"),
            new GuideCode(BlazorPagesFacts.KeepAlive),
            //#endif
        ],
        new("rename", "The About page must move from /about to /about-us. What do you change?",
        [
            new("constant", "The About constant in PageUrls", true, "Its routes, links and menu items all read it, so they follow."),
            new("search", "Every \"/about\" in the code, by search and replace", false, "No code types the path; they all read PageUrls.About."),
            new("page", "The @page directive of each AboutPage", false, "Pages declare [Route(PageUrls.About)], not @page \"/about\": the constant is the one place.", IsCode: true)
        ]));

    public static readonly GuideStop Head = new("head", "Page data", BitIconName.Header, "AppPageData: titles, previews and search engines",
        "One component per page fills the header, the browser tab and what search engines and link previews read.",
        [
            new GuideText("Each page renders one `AppPageData`. The header shows its title, and the document's head gets the page's tags, from the values it is given. Its `Description` is the page's meta description, in the user's language; the `[Description]` on its `PageUrls` constant is another thing, the English line for machines (stop 3)."),
            new GuideTable(["Parameter", "Where it shows"], BlazorPagesFacts.PageDataParameters),
            new GuideCode(BlazorPagesFacts.PageHead),
            new GuideList(
                "`<link rel=\"canonical\">` is the page's own address, with its culture and without its query, so `?utm_source=x` isn't a page of its own.",
                "`og:*` and `twitter:card` are what a link to the page shows where it is shared, in a chat or a social network.",
                "`App.razor`, in Server.Web, adds the `hreflang` alternates of each page: one per supported culture, one per language for its first culture, and `x-default`, the culture-less address.",
                "A tag every page needs goes in `AppHead`, not in a page."),
            new GuideCallout(true, "Crawlers need pre-rendering", "Search engines and link-preview bots read these tags from the first HTML they get, so they need pre-rendering on (the Blazor modes, pre-rendering and PWA board, `/boards/blazor-modes-pwa`)."),
            new GuideText("A page that a search should never land on, like a step of a flow the app sends people to or a page for troubleshooting, marks its `PageUrls` constant `[NoIndex]`: `Confirm`, `ForgotPassword`, `ResetPassword`, `OAuthConsent`, `Diagnostic`, `NotFound` and `NotAuthorized` are. A page people do search for but that isn't worth ranking, like sign-in and sign-up, takes `[NotInSitemap]` instead."),
            new GuideCode(BlazorPagesFacts.NoIndexUse),
            new GuideTable(["The page", "Search engines", "sitemap.xml and llms.txt"], BlazorPagesFacts.Indexing),
            new GuideText("Server.Web sends the header itself, so it holds with pre-rendering off, when the meta tag only exists once the page's scripts have run:"),
            new GuideCode(BlazorPagesFacts.NoIndexHeader)
        ],
        new("noindex", "Google lists your reset-password page, which only works with a code from an email. What do you add?",
        [
            new("noindex", "[NoIndex] on the ResetPassword constant in PageUrls", true, "It adds the noindex tag and the X-Robots-Tag header, and takes the page out of the sitemap.", IsCode: true),
            new("robots", "A Disallow line for it in robots.txt", false, "A crawler that may not read a page can still list its url from links; noindex is what keeps it out of the results."),
            new("head", "A robots meta tag in the page's own <AppPageData><Head>", false, "It would miss the header, which holds with pre-rendering off, and leave the page in the sitemap.", IsCode: true)
        ]));

    public static readonly GuideStop Nav = new("nav", "Menus", BitIconName.GlobalNavButton, "Put a page in the menus",
        "A page shows in the nav panel and, on phones, in the bar at the foot of the screen: two lists you add it to.",
        [
            new GuideText("A page with a route opens from its address, but nobody finds it until it is in a menu. The app has two, and each is a list of its own:"),
            new GuideVisual(BlazorPagesVisuals.Nav),
            new GuideText("The nav panel at the side, or with the Sales module the bar at the top, lists every page the user may open. `MainLayout.razor` declares its items in markup, each an `AppNavItem` in the order it shows, inside an `<AuthorizeView Policy=\"...\">` when only some users may open its page, and grouped in an `AppNavGroup`, as Management is:"),
            new GuideCode(BlazorPagesFacts.NavPanelItem),
            new GuideText("The bar at the foot of the screen, `NavBar.razor`, shows only below 960px wide, and has room for a few of the most used pages. An option the user may not open goes in an `<AuthorizeView Policy=\"...\">`:"),
            new GuideCode(BlazorPagesFacts.NavBarOption),
            new GuideList(
                "The items link to the page under the current culture (`UrlOf`, and `AppNavItem.Href` in the panel), the address a full load serves it under, so a search engine that follows one meets no redirect.",
                "`AdditionalUrls` lists every other address of the page, so the item is marked as current whichever one opened it.",
                "Other links, in a page's content or the account menu, use the plain constant."),
            new GuideCallout(false, "The Workbench draws the same menus", $"The Workbench shows the app's pages inside a copy of its chrome, `{BlazorPagesFacts.ChromeShellFile}` and its `.razor.cs`. Both menus carry a `[mirror]` comment that names it: add the item there too, the same text and icon."),
            new GuideCallout(false, "A new page, in order", "Its constant in `PageUrls`; its three files in `Client.Core/Components/Pages/<Feature>/`, with both `[Route]`s, its `[Authorize]` policies and `@inherits AppPageBase`; its `AppPageData`; then its items in `MainLayout.razor`, in `NavBar.razor` if it is among the most used, and in the Workbench's chrome.")
        ],
        new("bar", "You added Reports to the nav panel. On a phone, it isn't in the bar at the foot of the screen. Why?",
        [
            new("list", "The bar is NavBar.razor, a list of its own", true, "Add it there too, if it is among the few pages used most."),
            new("hidden", "The nav panel hides its items on phones", false, "The panel still has it, behind the menu button; the bar is another list."),
            new("policy", "Its policy is checked differently on phones", false, "The same policies apply everywhere; the bar simply doesn't list the page.")
        ]));

    public static readonly GuideStop Styles = new("styles", "Scoped styles", BitIconName.Design, "Styles: scoped by default, global by exception",
        "A page's .razor.scss styles only its own elements; app.scss styles the whole app.",
        [
            new GuideText("When you build, sass compiles each `.razor.scss` to a `.razor.css` beside it, before Blazor gathers the components' styles. Blazor then gives every element a component renders an attribute of its own, like `b-3xk9q2m1fd`, and rewrites the component's selectors to require it. That's what keeps a page's styles off every other page:"),
            new GuideVisual(BlazorPagesVisuals.Scope),
            new GuideText($"The elements a child component renders, like the ones `{BlazorPagesFacts.ScopedChild}` draws, don't carry the page's attribute, so a plain selector never reaches them. `::deep` moves the attribute onto an ancestor: `::deep .{BlazorPagesFacts.ScopedClass}` becomes `[b-…] .{BlazorPagesFacts.ScopedClass}`, any `.{BlazorPagesFacts.ScopedClass}` inside the page's own `{BlazorPagesFacts.ScopedWrapper}`. So keep an element of the page's own around the child, and use `::deep` only on a class you passed in through `Class` or `Classes` (stop 8)."),
            new GuideCode(BlazorPagesFacts.SassBuild),
            new GuideText("`Client.Core` compiles its `Components` folder and `Styles/app.scss`, the global stylesheet, which becomes `wwwroot/styles/app.css` and applies everywhere. It's for what every page shares: resets, the base of each HTML element, the font, and a few utility classes such as `.max-width` and `.selectable`."),
            new GuideCode(BlazorPagesFacts.AppScss),
            new GuideText("`_media-queries.scss` gives the breakpoints as mixins, as `@include lt-sm { ... }`:"),
            new GuideTable(["Mixin", "Applies"], BlazorPagesFacts.Breakpoints)
        ],
        new("reach", "Your page's .razor.scss sets td { height: 44px }, and the BitDataGrid on it doesn't change. Why?",
        [
            new("scope", "The grid's cells are BitDataGrid's markup, which lacks your page's scope attribute", true, "A scoped selector only reaches the page's own elements; style the grid through its parameters, Classes or Styles (stop 8)."),
            new("important", "Scoped styles need !important to beat the library's", false, "The rule never matches the cells at all, so no weight helps.", IsCode: false),
            new("build", "The .razor.scss isn't compiled until you rebuild by hand", false, "sass compiles it with every build; it compiled fine and matched nothing.")
        ]));

    public static readonly GuideStop Tokens = new("tokens", "Theme tokens", BitIconName.Color, "Theme tokens, never a color",
        "Colors, shadows, sizes and spacing come from the theme, so they follow dark mode, the design system and the user's accent.",
        [
            new GuideText("bit BlazorUI's theme sets CSS variables, `--bit-clr-bg-pri` and the rest, and switches their values with the theme. `_bit-css-variables.scss` names each one as an SCSS variable, and every `.razor.scss` imports it. A token is a role, background or border, not a color, so the same rule is right in light, in dark, in each design system and with each accent color the user picks."),
            new GuideVisual(BlazorPagesVisuals.Theme),
            new GuideCode(BlazorPagesFacts.CssVariables),
            new GuideList(
                "Colors: primary through error, then foreground, background and border in primary, secondary and tertiary, and the neutrals.",
                "And shadows (`$bit-box-shadow-card`), shape (`$bit-shape-radius-surface`), size (`$bit-size-control-md`), spacing, z-index, opacity, typography, motion (`$bit-motion-duration`), layout, breakpoints and the safe-area insets (`$bit-env-inset-top`), with the height and width a page has once they're taken off (`$bit-env-height-available`)."),
            new GuideText("The phone's bottom bar is styled only with them:"),
            new GuideCode(BlazorPagesFacts.NavBarStyles),
            new GuideCallout(true, "A fixed color breaks dark mode", "`background-color: #ffffff` or `color: black` stays the same when the theme changes: a white card on a dark page, black text on a dark background. Use the token for the role instead."),
            new GuideText("In C# and Razor, the same rule goes through `BitColor` for a component's parameters, `BitCss.Class` for a class (`@BitCss.Class.Color.Background.Primary.Main`) and `BitCss.Var` for an inline style (`border-color:var(@BitCss.Var.Color.Border.Primary.Main)`):"),
            new GuideCode(BlazorPagesFacts.ParameterColor)
        ],
        new("dark", "Users who switch to dark mode report one glaring white card. What did its .razor.scss most likely do?",
        [
            new("fixed", "Set its background to a fixed color, not $bit-color-background-secondary", true, "A fixed color stays the same in every theme; a token switches with it."),
            new("media", "Forget to import _media-queries.scss", false, "That file only brings the breakpoints; colors come from _bit-css-variables.scss."),
            new("deep", "Style it through ::deep", false, "::deep changes which elements a rule reaches, not the colors it sets.", IsCode: false)
        ]));

    public static readonly GuideStop Components = new("components", "bit BlazorUI", BitIconName.Puzzle, "bit BlazorUI: use it, style it through its API",
        "The UI is bit BlazorUI components, styled through their parameters before any CSS.",
        [
            new GuideText("Build the UI from bit BlazorUI's components, `BitButton` rather than `<button>`, `BitTextField` rather than `<input>`, `BitStack` and `BitGrid` for layout: they come themed, accessible, right-to-left ready and the same on every page. Each component also opens its inner parts to you, so styling it rarely needs CSS that reaches inside it. Try these in order:"),
            new GuideVisual(BlazorPagesVisuals.Ladder),
            new GuideText("A part bag styles a part of the component by name, typed and checked when you build: `Styles` takes inline styles, which can come from C# variables, and `Classes` takes a class of yours."),
            new GuideCode(BlazorPagesFacts.StylesBag),
            new GuideCode(BlazorPagesFacts.ClassesBag),
            new GuideText("A class passed through `Class`, on the component's root, or `Classes`, on one of its parts, lands on an element the component renders, so the page's styles reach it with `::deep`. That's the one use of `::deep` on a bit component:"),
            new GuideCode(BlazorPagesFacts.ClassesBagStyles),
            new GuideCallout(true, "Never its internals", "Don't target the library's own `.bit-*` class names, its private `--bit-<abbr>-*` variables or the bare elements it renders, like `thead` or `td`: they change without notice, and the next version of the library breaks your page."),
            new GuideText("When a component takes the same value on every page, set it once in `AppBitParams` through its `Bit<Name>Params` class, made in a `BitDeferredParams` so the app makes it only once a component reads it; a value written on an instance still wins:"),
            new GuideCode(BlazorPagesFacts.BitParams),
            new GuideText("[bit BlazorUI's documentation](https://blazorui.bitplatform.dev) has every component's parameters, parts, variables and live examples. Your AI agent reads the same from the `bitfabric-public` MCP server the project configures in `.mcp.json`: ask it how to add a filter to a `BitDataGrid`, make a `BitModal` full screen or lay out a page with `BitGrid` as you would with Bootstrap, and it looks the answer up with `SearchBitBlazorUI`, `GetBitBlazorUIComponent`, `GetBitBlazorUIComponentExamples`, `GetBitBlazorUIType`, `GetBitBlazorUIThemingGuide` and `FindBitBlazorUIIcons`, from the library's own documentation rather than from memory.")
        ],
        new("full", "The sign-out dialog's two buttons must be full width. Which do you write?",
        [
            new("styles", "Styles=\"@(new() { OkButton = \"width:100%\", CancelButton = \"width:100%\" })\"", true, "The parts have names, checked when you build, and nothing else changes.", IsCode: true),
            new("internal", "::deep .bit-dlg-okb { width: 100% }", false, "That's the library's own class name, which changes without notice.", IsCode: true),
            new("global", "button { width: 100% } in app.scss", false, "That stretches every button of the app, not this dialog's.", IsCode: true)
        ]));

    public static readonly GuideStop Platform = new("platform", "Platform pages", BitIconName.Devices3, "Pages of one platform's own",
        "A page that needs native features can live in that app's project, with the same route.",
        [
            new GuideText("Pages live in `Client.Core`, which every app shares. A page that needs a platform's native features can live in that platform's project instead, and call them directly, with no interface for each platform to implement. `AboutPage` is one: there is one in each app's project, all on `PageUrls.About`, and none in `Client.Core`. Each app loads `Client.Core` and its own project, so each finds one; the Linux app builds Client.Maui's."),
            new GuideTable(["Project", "Its AboutPage reads"], BlazorPagesFacts.AboutPages),
            new GuideCode(BlazorPagesFacts.MauiAbout),
            new GuideCode(BlazorPagesFacts.WindowsAbout),
            new GuideCode(BlazorPagesFacts.WebAbout),
            new GuideText("Where a feature belongs in `Client.Core` and only a part of it is native, it stays there behind an interface each platform implements (the Dependency Injection guide). A page used by one app only goes in that app."),
            new GuideText("The platform projects compile their own `.razor.scss` files with `Client.Core`'s sass, before the build gathers scoped styles, so even the first build of a fresh clone has them. Their styles import `Client.Core`'s breakpoints and tokens from `../../../Boilerplate.Client.Core/Styles/abstracts/`:"),
            new GuideCode(BlazorPagesFacts.PlatformSass)
        ],
        new("battery", "The About page should show the battery level, in the MAUI app only. Where does that code go?",
        [
            new("maui", "Client.Maui's AboutPage, calling MAUI's Battery API directly", true, "The page is already MAUI's own, so it reaches native APIs with nothing in between."),
            new("ifdef", "Client.Core's page, inside if (AppPlatform.IsAndroid)", false, "Client.Core is shared by every app and doesn't reference MAUI, so MAUI's Battery API isn't there to call."),
            new("interface", "An IBatteryService in Client.Core that every platform implements", false, "It works, but an interface for a page only one app shows is code for nothing.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Files, Base, Routes, Head, Nav, Styles, Tokens, Components, Platform];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Page, "A page is .razor, .razor.cs (a partial class) and .razor.scss, side by side."),
        new(BitIconName.Org, "Inherit AppComponentBase or AppPageBase; override OnInitAsync, OnParamsSetAsync, OnAfterFirstRenderAsync; wrap handlers in WrapHandled."),
        new(BitIconName.Link, "Every address is a PageUrls constant, routed with and without {culture?}; never type a path."),
        new(BitIconName.Header, "AppPageData sets the titles and the head; [NoIndex] or [NotInSitemap] on the constant keeps search engines off."),
        new(BitIconName.GlobalNavButton, "Add a page to MainLayout.razor, to NavBar.razor if it is among the most used, and to the Workbench's chrome."),
        new(BitIconName.Design, "Styles are scoped to the page; ::deep only on a class you passed in; app.scss is for what every page shares."),
        new(BitIconName.Color, "Theme tokens, never a fixed color, in SCSS, Razor and C#."),
        new(BitIconName.Puzzle, "bit BlazorUI components, styled by parameter, then Styles or Classes, then their CSS variables."),
        new(BitIconName.Devices3, "A page that needs native features can live in its platform's project, on the same route.")
    ];
}
