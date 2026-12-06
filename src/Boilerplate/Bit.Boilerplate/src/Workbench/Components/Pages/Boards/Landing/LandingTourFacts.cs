//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Landing;

/// <summary>
/// The landing page, stop by stop, read from the code each stop points at, in the template's conditions of what each part
/// describes.
/// </summary>
public static class LandingTourFacts
{
    public static readonly GuideStop Site = new("site", "The site", BitIconName.Globe, "A site of its own, next to the app",
        "The public site people read before they install the app or sign up, in two projects that reference none of the app's.",
        [
            new GuideText("Besides the app, the project ships its landing page: the public site people find in search results, open from an ad or a shared link, and read before they install the app or sign up. It lives in `src/LandingPage`, in two projects:"),
            new GuideVisual(LandingVisuals.Map),
            new GuideText("It references none of the app's projects, so it builds, runs and deploys on its own, and a change to the app never breaks it. Its build only copies three files from the app: the Vazirmatn font, the favicon and the app's icon."),
            new GuideText("It comes with sample landing pages for nine kinds of business, each under its own path (`/ecommerce`, `/ecommerce/about` and so on) with its own pages, look, texts and chat, and a gallery of all of them at `/`. You keep the sample closest to your product, or parts of several, make it your home page and delete the rest."),
            new GuideText("The server maps its own endpoints first, then the client's pages, which it prerenders:"),
            new GuideCode(LandingFacts.Endpoints),
            new GuideCallout(false, "Its own conventions", "Texts are resx keys, in each sample's own `<Sample>Strings.resx` and `<Sample>Strings.fa.resx`, or in `LandingStrings.resx` for what the samples share. Components inherit `LandingComponentBase`, and pages `LandingPageBase`. The app's conventions that name its own types and files (`AppComponentBase`, `WrapHandled`, `AppBitParams`, `_bit-css-variables.scss`, `Localizer[\"...\"]` literals) don't apply here: the `landing-page` skill and the samples' own code show its ways.")
        ],
        new("reuse", "You'd like the landing page to show a card the app's Client.Core already has. What fits the project?",
        [
            new("own", "Build a card of its own in the landing page's client", true, "The site references none of the app's projects, so it builds and deploys on its own and stays small to download."),
            new("reference", "Reference Client.Core from the landing page's client", false, "Then a change to the app can break the site, and every visitor downloads the app's code."),
            new("shared", "Move the card to Shared, so both can use it", false, "The landing page doesn't reference Shared either; its Directory.Build.props even removes the app's global usings of it.")
        ]));

    public static readonly GuideStop Run = new("run", "Run it", BitIconName.Play, "Run it on its own",
        "dotnet watch in its server's folder; it needs no database and no keys.",
        [
            new GuideList(
                "`bit new` and `bit setup` build it, without starting it, so its first start doesn't wait for a build.",
                "Run `dotnet watch` in `src/LandingPage/Boilerplate.LandingPage.Server`, on its own. It answers at `http://localhost:7030` (its `Properties/launchSettings.json`).",
                "`bit share 7030 --allowed-mail <email>` gives it a link that opens on your phone or another computer while it runs, only for the addresses you name, each after a code Cloudflare emails them."),
            new GuideText("In Development it runs on Blazor Server, as the app does, so an edit shows without a WebAssembly build. Every deployed environment keeps WebAssembly (stop 10):"),
            new GuideCode(LandingFacts.DevelopmentMode),
            //#if (aspire == true)
            new GuideText("The Aspire app host lists it too, as `landingpage`, and starts it only when you press its start in the dashboard; it then sends its emails to Mailpit and its telemetry to the dashboard. The `landing-page` skill runs it with `dotnet watch` on its own."),
            new GuideCode(LandingFacts.AppHost),
            //#endif
            new GuideCallout(false, "No database, no keys", "Without an AI key, the chat streams a sample answer word by word. Without an SMTP server (`ConnectionStrings:smtp`), the waitlist's emails, their links included, are written to the log, and `/health` answers `Degraded`.")
        ],
        new("email", "On a fresh project you join a sample's waitlist, and no email arrives. What's wrong?",
        [
            new("log", "Nothing: without an SMTP server the email and its links are in the log", true, "With no ConnectionStrings:smtp the server logs each email instead of sending it, so you can still follow its links."),
            new("database", "The waitlist needs a database first", false, "It keeps its entries in memory and needs no database."),
            new("key", "The AI key is missing", false, "The key is the chat's alone; without it the chat streams a sample answer.")
        ]));

    public static readonly GuideStop Samples = new("samples", "Samples", BitIconName.ViewAll, "Nine samples, one per kind of business",
        "Each has its own path, pages, look, texts and chat, and they share their building blocks.",
        [
            new GuideVisual(LandingVisuals.Samples),
            new GuideText("Every sample also has its legal pages (privacy, terms, cookies, imprint and accessibility) and a not-found page of its own, and the ones that collect a waitlist have the pages its emails link to, `/<sample>/waitlist/confirm` and `/<sample>/waitlist/unsubscribe`."),
            new GuideText("A sample is a `LandingSite` in its own `<Sample>Site.cs`, listed in `LandingSites.All`. Its key is more than a label: the chat's facts, the preview image, the gallery's colors and the tour all find the sample by it."),
            new GuideCode(LandingFacts.FitnessPlatforms),
            new GuideText("The samples share their building blocks, in `Components/Common`, and each one picks what fits its business:"),
            new GuideList(
                "the waitlist form, the store badges, the QR code and the App Store rating (stop 4);",
                "the chat, in one of three looks (stop 5);",
                "`LandingHead`, each page's title, description, canonical link, language alternates, preview image and structured data (stop 6);",
                "the language switch and suggestion, and the light and dark toggle;",
                "the legal page, the not-found panel, an announcement bar, a countdown, an FAQ, share buttons and a consent banner."),
            new GuideText("Every sample installs and works as a PWA, with a web app manifest of its own: a visitor who installs it gets that sample, under its own name, starting at its own page.")
        ],
        new("pick", "A customer wants a landing page for their hotel booking software, with pricing and a press kit. Where do you start?",
        [
            new("lodgeboard", "From Lodgeboard, /hotel-software", true, "It sells software to hotels and already has pricing and press pages."),
            new("alder", "From Alder & Salt, /hotel: it's about hotels", false, "That's a hotel selling its rooms to guests, not software to hotels."),
            new("notch", "From Notch, the smallest, adding what's missing", false, "You'd build pricing and press yourself, while Lodgeboard has them.")
        ]));

    public static readonly GuideStop Launch = new("launch", "Waitlist & stores", BitIconName.Rocket, "Before launch a waitlist, after it the stores",
        "Each platform's status in <Sample>Site.cs sets the sample's launch state, and the state sets what its page offers.",
        [
            new GuideText("A platform is `ComingSoon`, `PreOrder` or `Live`, with its store link once it has one. The sample's launch state follows from them:"),
            new GuideCode(LandingFacts.LaunchMode),
            new GuideVisual(LandingVisuals.Launch),
            new GuideText("Before launch, the waitlist: the visitor leaves an email address, confirms it from an email, and can leave with the unsubscribe link every email carries. Joining again resends the confirmation, at most every ten minutes, so the form can't flood an inbox."),
            new GuideText("A hidden field and a minimum fill time keep bots out, and a bot gets a believable success rather than a reason to try again. On top of that, the server lets one visitor try five times in ten minutes."),
            new GuideCode(LandingFacts.BotCheck),
            new GuideCallout(true, "The waitlist lives in memory", "Every restart empties it, until you implement `IWaitlistStore` over your API, your database or your mailing list service, and register yours in place of `InMemoryWaitlistStore` (in `AddLandingWaitlist`, `WaitlistService.cs`)."),
            new GuideCode(LandingFacts.WaitlistStore),
            new GuideText("After launch, the stores:"),
            new GuideList(
                "the official App Store, Google Play and Microsoft Store badges, the visitor's own device first (macOS and iOS share the App Store badge, so a macOS link gets one only when there's no iOS link);",
                "a QR code, `/<sample>/download.svg`, that opens the right store on the phone that scans it;",
                "one link, `/<sample>/download`, that sends each phone to its own store with the campaign it came from, or back to the sample's download section when its platform is `ComingSoon` or has no link;",
                "the App Store rating, read from Apple for the sample's `AppleAppId` and shown once the app has a rating."),
            new GuideCode(LandingFacts.Download),
            new GuideText("At launch, send the confirmed entries the launch announcement, `WaitlistService.SendLaunchAnnouncementAsync`, once, from wherever the list is kept: nothing in the project calls it for you.")
        ],
        new("staged", "Your app is out on iOS, and Android is coming. How do you set the sample's platforms?",
        [
            new("ios", "iOS Live with its store link, Android ComingSoon", true, "The sample is then Staged: the App Store badge shows, and Android shows as coming."),
            new("both", "Both Live, Android without a link", false, "A Live platform without a link shows no badge, and /download sends those phones back to the page."),
            new("wait", "Both ComingSoon until Android is out", false, "Then the sample stays before launch, and iPhone visitors get a waitlist for an app they could install today.")
        ]));

    public static readonly GuideStop Chat = new("chat", "The chat", BitIconName.Chat, "A chat that answers from your facts",
        "Three looks, a WebSocket per question, and answers only from the facts each sample's team writes.",
        [
            new GuideTable(["Look", "Where it sits", "Samples"],
            [
                ["`Bubble`", "a button in the corner that opens it", "Fernhouse, Brightlane, Lodgeboard, Notch and the gallery"],
                ["`Inline`", "a panel inside the page", "Little Copper, Pulsepath"],
                ["`Concierge`", "a tab at the side", "Northside Market, Alder & Salt, Sumwise"]
            ]),
            new GuideText("It's built on Bit.BlazorUI.AI. Each question opens a WebSocket of its own and speaks the library's own message format, `BitAiWebSocketTransport` in the browser and `MapBitAiWebSocket` on the server, with no SignalR in the client. Under Blazor Server, in Development, the question goes straight to the server's `LandingChatService`, with no socket."),
            new GuideCode(LandingFacts.ChatSocket),
            new GuideList(
                "It streams its answers, and takes a question by voice where the browser can hear one.",
                "Under each answer it offers the page's other questions, the ones the visitor hasn't asked yet.",
                "A new question cuts the current answer short.",
                "It keeps the conversation in the tab's session storage, one per sample, across the sample's pages, a reload and a change of language."),
            new GuideText("Its code isn't downloaded until the visitor reaches for it: the download starts as soon as a pointer, a finger or the focus is on its button, so it's mostly ready by the click. Its stylesheet and script come with every page, cut to the parts it uses."),
            new GuideText("The gallery has a chat of its own, which knows every sample and shows the ones closest to the visitor's product as cards they can open: the model calls a `ShowSamples` tool with their keys."),
            new GuideText("A sample's chat answers only from its facts in `LandingChatPrompts.cs`, so teaching it means editing them, and keeping them true and in step with the page:"),
            new GuideCode(LandingFacts.ChatRules),
            new GuideList(
                "It refuses a socket from another site's page: browsers apply no CORS to WebSockets, so the server compares the `Origin` with its own host.",
                "Each visitor may ask 30 questions in ten minutes, and gets a message they can read past that; a limit of 40 sockets per visitor in ten minutes turns away whatever ignores it.",
                "It sends the model only the conversation's newest 12 turns, each question at most 1,000 characters.")
        ],
        new("unknown", "A visitor asks Fernhouse's chat whether it ships to Canada, and its facts don't say. What does it answer?",
        [
            new("dontknow", "That it doesn't know, pointing to the page's contact options", true, "Its rules: answer only from the facts, and never make up prices, dates, features or policies."),
            new("model", "Whatever the model knows about shipping", false, "It's told to answer only from the facts below its rules."),
            new("silent", "Nothing: it answers only questions its facts list", false, "It answers what the facts cover, and says it doesn't know the rest.")
        ]));

    public static readonly GuideStop Found = new("found", "Search & languages", BitIconName.Search, "Found by search engines, read in two languages",
        "Every page carries its own head for crawlers and link previews, in English and Persian.",
        [
            new GuideText("Every page has its own title, description, canonical link, language alternates, preview image and structured data (the organization, the app, the FAQ), set with `LandingHead`. The server writes `sitemap.xml`, `robots.txt` and `llms.txt` from the pages' routes, so a new page needs no entry:"),
            new GuideCode(LandingFacts.SitemapPages),
            new GuideText("A page that search engines shouldn't list, like the waitlist's confirm and unsubscribe pages, passes `NoIndex` to its `LandingHead` and carries `@attribute [NoIndex]`, which leaves it out of `Pages`. The landing page's tests fail when the two disagree on a page."),
            new GuideList(
                "`Site:AllowIndexing` is on only in `appsettings.Production.json`. Everywhere else every response carries `X-Robots-Tag: noindex, nofollow`, so Development and Test stay out of search results.",
                "`Site:GoogleSiteVerification` and `Site:BingSiteVerification` add the search consoles' verification tags.",
                "The picture a shared link shows is `images/og/<sample>.png` under the client's `wwwroot`, 1200 by 630."),
            new GuideText("Two languages, both directions: English at `/...` and Persian at `/fa-IR/...`, each with its own fonts, and a suggestion to switch when the browser prefers the other one. Only the page's language's data is downloaded, so a link into the other language reloads the page."),
            new GuideCode(LandingFacts.Cultures),
            new GuideText("Setting the project's `InvariantGlobalization` to `true` (in `src/Directory.Build.props`, or `-p:InvariantGlobalization=true` on a build) leaves only English. Its English and Persian resx files are kept side by side by the `landing-page` skill, since `bit translate` doesn't read `src/LandingPage` until you add it. To add a language, add it to `LandingCultures.cs`, add `src/LandingPage` to `ResxPaths` in `Bit.ResxTranslator.json`, and run `bit translate` (the Localization board, `/boards/localization`)."),
            new GuideText("Light and dark follow the visitor's system until they choose.")
        ],
        new("sitemap", "You add a /crm/integrations page. What do you add to sitemap.xml?",
        [
            new("nothing", "Nothing: the sitemap lists every page with a fixed route", true, "SeoEndpoints reads the routes of the client's pages, in every language."),
            new("pages", "A line in SeoEndpoints.Pages", false, "Pages is read from the routes, so the new page is there already."),
            new("persian", "Its Persian address, by hand", false, "The sitemap writes each page's languages itself.")
        ]));

    public static readonly GuideStop Built = new("built", "How it's built", BitIconName.SpeedHigh, "Speed, caching and analytics",
        "Prerendered, small to download, safe to cache, without scripts for crawlers, and analytics only with consent.",
        [
            new GuideText("Prerendered: the server renders each page to HTML, so a crawler, a link preview and a visitor on a slow phone all see it at once, then WebAssembly takes over. bit Bswup runs it as a PWA in `AlwaysPrerender` mode: its service worker never answers a page from the device's cache, so every visit gets the page from the server (or a CDN's copy of it, below), while the app's files come from the device's cache. A new version reloads the page as soon as it's ready."),
            new GuideCode(LandingFacts.AlwaysPrerender),
            new GuideText("Small to download:"),
            new GuideList(
            [
                "trimmed, and minified with Bit.Minifier;",
                "the chat's code and the tour lazy-loaded, in a build that isn't AOT;",
                "bit BlazorUI's stylesheets and scripts cut at publish to the parts the site uses;",
                "only the page's language's data downloaded;",
                "fonts self-hosted as small subsets;",
                "static files precompressed with Brotli, and responses compressed outside Development with Brotli and Gzip.",
                //#if (framework == 'net11.0')
                "The project targets .NET 11, so responses are compressed with Zstandard too."
                //#endif
            ]),
            new GuideCode(LandingFacts.LazyLoad),
            new GuideText("Cacheable: the pages set no cookies, the antiforgery check included (`LandingAntiforgery`), so a CDN can cache them."),
            new GuideTable(["Response", "Cache-Control", "Why"],
            [
                ["a static file whose URL carries `?v=`", "`public`, 7 days", "its URL changes with its content"],
                ["a page, to a visitor", "the browser asks every visit; a CDN keeps it 10 minutes", "fresh for the visitor, cheap for the server"],
                ["a page, to a crawler or a benchmark", "`private`", "it has no scripts, so no CDN may hand it to a visitor"],
                ["`/<sample>/download`", "`private, no-store`", "where it sends depends on the device"],
                ["anything, in Development", "`no-cache`", "an edit shows on the next load"]
            ]),
            new GuideText("No scripts for crawlers and benchmarks: search engine crawlers, Lighthouse and PageSpeed Insights get the prerendered page without its JavaScript tags, so a benchmark isn't charged for code a visitor's device already keeps, and a crawler reads the page as it is."),
            new GuideCode(LandingFacts.OmitScripts),
            new GuideCallout(true, "Crawlers need a rule on your CDN", "The server can't help with a copy the CDN already holds: a page a visitor's request left in the CDN's cache has its scripts, and a crawler would get that copy. Add a rule on the CDN that sends crawlers and benchmarks past its cache, to the server."),
            new GuideText("Light on the server: the waitlist and the chat have rate limits of their own (stops 4 and 5), the App Store is asked only about the samples' own apps, with its answer cached for six hours, and the chat checks where its connection comes from, keeps conversations short and answers only from its facts."),
            new GuideText("Analytics only with consent: bit Belemetry sends page views, interactions and performance to Azure Monitor only after the visitor agrees in the consent banner, and without cookies. Errors are sent either way, as a legitimate interest (a GDPR ground that needs no consent)."),
            //#if (sentry == true)
            new GuideText("Errors go to Sentry too, once the client's `appsettings.json` has a `Sentry:Dsn`."),
            //#endif
            new GuideCode(LandingFacts.Consent)
        ],
        new("benchmark", "PageSpeed Insights reports no JavaScript at all on your home page. Is something broken?",
        [
            new("fine", "No: benchmarks and crawlers get the page without its scripts", true, "App.razor leaves them out for Lighthouse and crawlers, and marks that response private."),
            new("failed", "Yes: the scripts failed to load", false, "The server left them out on purpose; a visitor's browser gets them."),
            new("cdn", "Yes: the CDN stripped them", false, "The server did, and marked the response private so a CDN never keeps it.")
        ]));

    public static readonly GuideStop Tour = new("tour", "The tour", BitIconName.MapPin, "The gallery's tour",
        "A guided walk through the samples on bit Bonboarding, which goes on working when a sample is deleted.",
        [
            new GuideText("The gallery offers a tour of the samples and what comes built into them: working pieces of the apps, the launch states, the store links and the App Store listing, the chat as a bubble and as a side tab, the waitlist, the inner pages, prices in the visitor's currency, the two languages and themes, the privacy choices, the legal and not-found pages, and what search engines get. Along the way it opens a chat by itself and presses the buttons of Lodgeboard's front-desk demo to check two guests in, and on the steps over a working demo the visitor can use the demo under the spotlight."),
            new GuideText("It runs on bit Bonboarding, which is downloaded only when a visitor starts it, keeps no progress in the browser and wears the gallery's look on every sample. The steps are in `LandingTourSteps.cs`, each with the page it opens and the element it points at, and their texts in `TourStrings.resx` and `TourStrings.fa.resx`."),
            new GuideCode(LandingFacts.TourStep),
            new GuideText("A step whose sample is gone is left out, and one whose element isn't there after three seconds shows in the middle of the screen.")
        ],
        new("deleted", "You delete the Little Copper sample. What happens to the tour?",
        [
            new("skips", "Its waitlist step is left out, and the rest runs", true, "Each sample's steps are added only while LandingSites has the sample."),
            new("breaks", "The tour stops at that step", false, "The step is never added, so there's nothing to stop at."),
            new("first", "It doesn't build until you delete its steps", false, "The steps find the sample by its key, a string, so the build doesn't depend on it.")
        ]));

    public static readonly GuideStop Yours = new("yours", "Make it yours", BitIconName.Edit, "Make it yours",
        "Pick a sample, make it your home page, brand it, fill it with your facts and launch it.",
        [
            new GuideText("Your AI agent knows the landing page through its `landing-page` skill (`.github/agents/landing-page.agent.md`): ask it to make a sample your home page, to change its texts, look or pages, or to launch it. Here are the steps, worked once:"),
            new GuideList(
                "Keep the sample whose layout comes closest to your product, and bring the pages or sections you want from others into it.",
                "Delete the gallery, with its chat and its tour, and the other samples, with their styles, images and chat facts. Notch also has a copy among the Workbench's pages (`src/Workbench/Components/Pages/LandingPages/Minimal`), which goes with it.",
                "Make it home: give it an empty `Path` in its `<Sample>Site.cs`, and give its home page the routes the gallery had, `/` and `/{culture:nonfile}` (a first segment that isn't a file name, such as `fa-IR`). Its other pages then answer at `/about`, `/fa-IR/about` and so on.",
                "Brand it: the sample's palette, fonts and shapes are in `Styles/sites/_<sample>.scss`, and the `rebrand` skill re-skins it together with the app.",
                "Replace the fictional parts: the samples' companies, people, ratings and quotes are made up. Before you launch, the sample you keep needs your real company details, legal texts, reviews and links.",
                "Replace its preview image, `images/og/<sample>.png` under the client's `wwwroot`, 1200 by 630.",
                "Teach the chat your product: its facts are in `LandingChatPrompts.cs`.",
                "Give the waitlist a home of its own, an `IWaitlistStore` (stop 4).",
                "Give it its settings (stop 10): the site's address in `TrustedOrigins`, an SMTP server and the chat's AI key.",
                "Launch: set each platform that is out from `ComingSoon` or `PreOrder` to `Live`, with its store link and, for the rating, the App Store app id, then send the waitlist the launch announcement (stop 4).")
        ],
        new("about", "You made Fernhouse your home page and deleted the rest. /ecommerce/about now answers 404. Why?",
        [
            new("path", "With an empty Path, its pages answer at /about", true, "Every route of a sample is built from its Path; only its home page took the gallery's routes."),
            new("sitemap", "The sitemap still lists the old address", false, "The sitemap is read from the routes, so it lists /about already."),
            new("gallery", "The about page lost its route with the gallery", false, "Its route is its own, built from Path; it moved to /about.")
        ]));

    public static readonly GuideStop Settings = new("settings", "Settings", BitIconName.Settings, "Its settings",
        "The server's appsettings.json, and the client's own for what the browser reads.",
        [
            new GuideTable(["Setting", "What it does"],
            [
                ["`TrustedOrigins`", "The addresses the site is served from, such as `https://landing.example.com`, as in the app. The waitlist emails, the sitemap and the download QR code link to the address a request came in on only when it's listed here, since any client can write the `Host` header: from any other address those answer 400, while the pages still load. Localhost needs no entry."],
                ["`Site:AllowIndexing`", "Whether search engines may index the site. On only in `appsettings.Production.json`."],
                ["`Site:GoogleSiteVerification`, `Site:BingSiteVerification`", "The search consoles' verification codes."],
                ["`Email:DefaultFromEmail`, `Email:DefaultFromName`", "The sender of the waitlist emails."],
                ["`ConnectionStrings:smtp`", "The SMTP server, in the same format as the app's server. Without it, emails are logged and `/health` answers `Degraded`."],
                ["`AI:ChatOptions`, `AI:OpenAI:ChatModel`, `AI:OpenAI:ChatUseResponsesApi`, `AI:OpenAI:ChatApiKey`, `AI:OpenAI:ChatEndpoint`", "The chat's model and what it is sent: the same settings and user secrets as the app's server, so one key serves both."],
                ["`WebAppRender:BlazorMode`", "`BlazorWebAssembly`, always prerendered, since being found is what the site is for; Development runs on `BlazorServer`. We don't recommend Blazor Server or Auto for a deployed site."],
                ["`ApplicationInsights:ConnectionString`", "In the client's `appsettings.json`: where errors go, and analytics after consent. The server sends its logs, traces and metrics there too."],
                //#if (sentry == true)
                ["`Sentry:Dsn`", "In the client's `appsettings.json`: where errors go as well."],
                //#endif
                ["`OTEL_EXPORTER_OTLP_ENDPOINT`", "Where the server also sends them over OTLP, such as the Aspire dashboard."],
                ["`Belemetry:OtlpEndpoint`", "Where the browser sends them over OTLP/HTTP, when the server's own endpoint is one a browser can't reach, such as a gRPC one."]
            ]),
            new GuideCode(LandingFacts.Settings),
            new GuideText("The server checks its settings as it starts, so a missing sender, model or endpoint stops it with the reason rather than failing on the first email or question."),
            new GuideText("The client's settings are built into its assembly, and the server reads them first, so its own files and environment override them. What the browser reads, such as `ApplicationInsights:ConnectionString`, is set in the client's own `appsettings.json`.")
        ],
        new("host", "Behind your domain the waitlist answers 400, while it works on localhost. What's missing?",
        [
            new("trusted", "The site's address in TrustedOrigins", true, "The server links its emails only to an address it trusts, and answers any other with a 400; localhost is trusted without an entry."),
            new("cors", "A CORS rule for the domain", false, "The form posts to its own site; the 400 is the server refusing a host it doesn't trust."),
            new("indexing", "Site:AllowIndexing", false, "That only tells search engines whether to index the site.")
        ]));

    //#if (aspire == true)
    public static readonly GuideStop Deploy = new("deploy", "Deploy it", BitIconName.CloudUpload, "Deploy it with the app",
        "A service of its own in the Docker Compose project, built and deployed by the same CD as the app.",
        [
            //#if (cloudflare == true)
            new GuideText("It is a service of its own in the Docker Compose project, `landingpage`, built and deployed by the same CD as the app. Give it a hostname of its own, often the bare domain with the app on a subdomain such as `app.`, pointed at `http://landingpage:8080` through the Cloudflare Tunnel."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("It is a service of its own in the Docker Compose project, `landingpage`, built and deployed by the same CD as the app. Give it a hostname of its own, often the bare domain with the app on a subdomain such as `app.`, which Caddy sends to `landingpage:8080`."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideList(
                "Set the `LANDING_PAGE_ADDRESS` variable of the GitHub environment. Each deployment adds that address to the landing page's `TrustedOrigins` and to its `Belemetry:OtlpEndpoint`, checks that its `/alive` answers, and stops without it.",
                "The browser's telemetry posts to that address, whose `/v1/` paths go on to the Aspire dashboard the deployment runs beside the apps.",
                "Each of its settings comes from a secret of its own, such as `LANDINGPAGE__AI__OPENAI__CHATAPIKEY` for `AI:OpenAI:ChatApiKey`, or a variable for what isn't secret, except `ConnectionStrings:smtp`, which it gets from `SMTP_CONNECTION_STRING` like the app's server (the CI/CD board, `/boards/ci-cd`)."),
            new GuideText("The `deploy` skill (`.github/agents/deploy.agent.md`) walks through it.")
        ],
        new("address", "A deployment stops: \"landingpage.env has no public address to trust\". What do you set?",
        [
            new("variable", "The LANDING_PAGE_ADDRESS variable", true, "The deployment trusts the landing page's own address, read from it, and stops without one."),
            new("appsettings", "TrustedOrigins in the server's appsettings.json", false, "The deployment adds the address from LANDING_PAGE_ADDRESS, and checks that it answers."),
            new("secret", "A LANDINGPAGE__TRUSTEDORIGINS secret", false, "An address isn't secret, and the check that stopped reads LANDING_PAGE_ADDRESS.")
        ]));
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideStop Deploy = new("deploy", "Deploy it", BitIconName.CloudUpload, "The landing page isn't deployed yet",
        "This project has no .NET Aspire app host, so the CD doesn't deploy the server or the landing page.",
        [
            new GuideText("The CD deploys the landing page as a service of its own, `landingpage`, in the Docker Compose project .NET Aspire publishes from the app host, and this project was created without one. Bring .NET Aspire in with the `template-diff` skill (`.github/agents/template-diff.agent.md`), and the `deploy` skill (`.github/agents/deploy.agent.md`) sets up the rest."),
            new GuideText("Each of its settings then comes from a secret of its own, such as `LANDINGPAGE__AI__OPENAI__CHATAPIKEY` for `AI:OpenAI:ChatApiKey`, and the client's, such as its `ApplicationInsights:ConnectionString`, are built into its assembly from its own `appsettings.json`.")
        ],
        new("deploy", "You want the CD to deploy the landing page. What comes first?",
        [
            new("aspire", "Bring .NET Aspire in with the template-diff skill", true, "The deployment publishes the landing page from the app host; then the deploy skill sets up the rest."),
            new("job", "Turn its deploy job on", false, "There is none in this project: it comes with .NET Aspire."),
            new("docker", "Write a Dockerfile and a compose file by hand", false, "The CD expects the Compose project Aspire publishes.")
        ]));
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    //#if (advancedTests == true)
    public static readonly GuideStop Tests = new("tests", "Its tests", BitIconName.TestBeaker, "Its own tests",
        "A test project runs the site in its own process and checks it the way a crawler and a visitor reach it.",
        [
            new GuideText("`src/LandingPage/Boilerplate.LandingPage.Tests` runs the landing page in its own process. It needs no database, browser or keys. Run `dotnet test` in that folder; the project's CI runs it too. It checks that:"),
            new GuideList(
                "every page in the sitemap is prerendered with its title, description, canonical link, language alternates, one `h1` and valid structured data;",
                "a missing page answers 404 inside its sample's layout;",
                "the waitlist confirms, unsubscribes, keeps bots out and limits retries;",
                "the chat streams its answers and refuses other sites;",
                "the App Store is asked only about the samples' own apps.")
        ],
        new("heading", "A new page you add has two h1 headings. What tells you first?",
        [
            new("tests", "The landing page's tests, which prerender every page in the sitemap", true, "They read each page the way a crawler does, and expect one heading."),
            new("workbench", "The Workbench's tests", false, "They test the Workbench's pages, not the landing page's."),
            new("app", "The app's tests in src/Tests", false, "They run the app, which the landing page isn't part of.")
        ]));
    //#endif

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Site, Run, Samples, Launch, Chat, Found, Built, Tour, Yours, Settings, Deploy,
        //#if (advancedTests == true)
        Tests
        //#endif
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Globe, "src/LandingPage is a site apart from the app: a server that prerenders and a WebAssembly client, referencing none of the app's projects."),
        new(BitIconName.Play, "Run it with dotnet watch in its server's folder; it needs no database and no keys."),
        new(BitIconName.ViewAll, "Nine samples, one per kind of business: keep the closest, make it home and delete the rest."),
        new(BitIconName.Rocket, "Platforms ComingSoon or PreOrder mean a waitlist; Live means store badges, the QR code and /download. The waitlist lives in memory until you implement IWaitlistStore."),
        new(BitIconName.Chat, "The chat answers only from the facts in LandingChatPrompts.cs, over a WebSocket per question."),
        new(BitIconName.Search, "Every page has its own head; the sitemap comes from the routes; indexing is on only in Production."),
        new(BitIconName.SpeedHigh, "Prerendered on every visit, cacheable with no cookies, no scripts for crawlers and benchmarks, analytics only after consent."),
        new(BitIconName.MapPin, "The gallery's tour skips the steps of a deleted sample."),
        new(BitIconName.Edit, "The landing-page skill makes a sample yours: home, brand, real facts, chat and launch."),
        new(BitIconName.Settings, "TrustedOrigins must list the site's address, or the waitlist, the sitemap and the QR code answer 400."),
        //#if (aspire == true)
        new(BitIconName.CloudUpload, "It deploys as landingpage with the app; set LANDING_PAGE_ADDRESS."),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new(BitIconName.CloudUpload, "It deploys once the project has .NET Aspire."),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (advancedTests == true)
        new(BitIconName.TestBeaker, "Its own tests check every page the way crawlers and visitors reach it.")
        //#endif
    ];
}
