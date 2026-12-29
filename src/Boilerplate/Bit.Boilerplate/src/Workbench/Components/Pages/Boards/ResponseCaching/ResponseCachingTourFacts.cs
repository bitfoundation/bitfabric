//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ResponseCaching;

/// <summary>
/// How the project caches responses, stop by stop, read from the code each stop points at, in the template's conditions of
/// what each part describes.
/// </summary>
public static class ResponseCachingTourFacts
{
    public static readonly GuideStop Layers = new("layers", "Four layers", BitIconName.SpeedHigh, "Four caches between the user and your code",
        "A response can be kept in four places on its way to the user; one attribute says which, and for how long.",
        [
            new GuideText("A page or an api answer served from a cache costs the server nothing: no request reaches it, no query runs. A public page cached on the CDN is served from the edge server nearest the visitor, which is what lets a few servers carry millions of requests."),
            new GuideVisual(ResponseCachingVisuals.Flow),
            new GuideText("A request stops at the first layer that holds an answer. On the way back, each layer keeps the response for the lifetime it was given."),
            new GuideTable(["Layer", "Keeps it", "Best for"],
            [
                .. ResponseCachingFacts.Layers.Select(layer => new[] { layer.Name, layer.Lives, layer.BestFor })
            ]),
            new GuideCallout(true, "What you can't take back", "The browser and the in-memory cache live on the user's device, where no purge reaches. A wrong price cached there for `MaxAge` stays until it expires: keep `MaxAge` short, minutes, and put long lifetimes in `SharedMaxAge`, which the server can purge. A long `MaxAge` fits only what never changes under its url, like an attachment whose url carries its version (stop 9), or numbers that may be a day old.")
        ],
        new("unpurgeable", "A page is cached with MaxAge = 3600 * 24. You fix a wrong price on it and save, and its cache is purged. Who still sees the old price?",
        [
            new("devices", "Visitors who already loaded it, from their own browser or app memory, for up to a day", true, "A purge reaches the CDN edge and the output cache; the copies on users' devices aren't the server's to clear."),
            new("nobody", "Nobody: saving the data purges every cache", false, "Only the two shared layers can be purged. The browser and the app's memory keep MaxAge."),
            new("edge", "Visitors served by the CDN, until the edge refreshes", false, "The edge is one of the layers a purge clears; the stale copies are on the devices.")
        ]));

    public static readonly GuideStop Attribute = new("attribute", "The attribute", BitIconName.Code, "[AppResponseCache]: one line per endpoint",
        "Mark a page, an action or a minimal api endpoint, with a lifetime for the device and one for the shared caches.",
        [
            new GuideText("Put `[AppResponseCache]` on a Blazor page, a controller action or a minimal api endpoint. It caches whatever they return: HTML, JSON, XML or a file."),
            new GuideCode(ResponseCachingFacts.Attribute),
            new GuideList(
                "Lifetimes are in seconds. `MaxAge` is the lifetime in all four layers. On its own it sets the shared layers too: `SharedMaxAge` falls back to it.",
                "`SharedMaxAge` is the lifetime in the CDN edge and the output cache, the two the server can purge.",
                "Leave both at -1 and every request to the endpoint fails: `GetResponseCacheAttribute` throws an `InvalidOperationException`.",
                "`UserAgnostic` is stop 5, `CacheTagTemplate` stop 7 and `SkipOutputCache` stop 10.",
                "Every response it handles carries an `App-Cache-Response` header with the lifetime each layer got (stop 11)."),
            new GuideText("The usual pair for a public page: a day on the edge, which a purge can clear, and five minutes on the device, so going back to a page the user just saw costs nothing. On a page, that client lifetime holds only while a shared layer is on for it (stop 4)."),
            new GuideCode(ResponseCachingFacts.HomePage),
            new GuideText("The Terms page changes rarely, so the edge keeps it a week:"),
            new GuideCode(ResponseCachingFacts.TermsPage),
            new GuideText("An api action and a minimal api endpoint carry it the same way. NuGet's download counts are the same for everyone, so they're cached a day; the sitemaps a week, on the shared layers only:"),
            new GuideCode(ResponseCachingFacts.Statistics),
            new GuideCode(ResponseCachingFacts.Sitemap),
            new GuideCode(ResponseCachingFacts.MinimalApiSample),
            new GuideCallout(true, "The attribute alone does nothing", "Only an endpoint with `.CacheOutput(\"AppResponseCachePolicy\")` runs the policy that reads it. Controllers and Blazor pages get it where they are mapped; a minimal api endpoint you add needs it on its own line, as above."),
            new GuideCode(ResponseCachingFacts.Pipeline)
        ],
        new("mapget", "You add [AppResponseCache(SharedMaxAge = 3600)] to a new app.MapGet endpoint, and App-Cache-Response never shows up. Why?",
        [
            new("cacheoutput", "The endpoint has no .CacheOutput(\"AppResponseCachePolicy\")", true, "Without it the policy never runs for the endpoint, so nothing reads the attribute.", IsCode: true),
            new("maxage", "SharedMaxAge needs a MaxAge beside it", false, "SharedMaxAge alone is fine, as the sitemaps show; MaxAge is only for the device."),
            new("minimal", "Minimal apis can't be cached", false, "The sitemaps, robots.txt and llms.txt are minimal apis, cached for a week.")
        ]));

    public static readonly GuideStop Policy = new("policy", "The policy", BitIconName.Settings, "AppResponseCachePolicy: the lifetimes it works out",
        "For each request the policy turns the attribute into three lifetimes, client, edge and output, and switches off the ones this request mustn't use.",
        [
            new GuideText("`AppResponseCachePolicy` is the `IOutputCachePolicy` behind `CacheOutput(\"AppResponseCachePolicy\")`. It starts from the attribute's values, then rules turn layers off; -1 means off. The client lifetime covers both the browser and the in-memory cache."),
            new GuideCode(ResponseCachingFacts.Ttls),
            new GuideText("Try it on the project's own endpoints:"),
            new GuideVisual(ResponseCachingVisuals.Calculator),
            new GuideTable(["When", "Turns off", "Why"],
            [
                ["`ResponseCaching:EnableCdnEdgeCaching` is `false`", "edge", "no CDN in front of the app, or you don't want one caching"],
                ["`ResponseCaching:EnableOutputCaching` is `false`", "output", "the server keeps nothing"],
                ["`SkipOutputCache`", "output", "a file is too big for the server's memory budget (stop 10)"],
                ["the Development environment", "client", "you always see fresh responses while you work"],
                ["the caller is signed in and the endpoint isn't `UserAgnostic`", "all three", "the answer may be theirs alone (stop 5)"],
                ["the endpoint requires authorization", "edge", "the edge hands what it keeps to anyone who asks for the url, with no token (stop 5)"],
                //#if (multitenant == true)
                ["a signed-in member's url doesn't name her tenant, and the endpoint isn't `TenantAgnostic`", "client and edge", "it's the url anonymous visitors of the host ask for (stop 5)"],
                //#endif
                ["a page url names no culture", "client and edge", "the url doesn't say which language it holds (stop 6)"],
                ["a crawler or Lighthouse, Google's page audit, asks for a page", "edge and output", "App.razor sends them a page without scripts, which no one else may get"],
                ["the tag is longer than 1,024 characters", "edge", "Cloudflare can't purge a tag that long, and an edge entry that can't be purged is worse than none"]
            ]),
            new GuideText($"{ResponseCachingFacts.ShippedFlags} Change them where a deployment is configured, as `ResponseCaching__EnableOutputCaching=true` in its environment variables for one (the Configuration board, `/boards/configuration`); the deploy skill helps you pick the one it needs. Only a missing `ResponseCaching` section leaves both on."),
            new GuideCode(ResponseCachingFacts.ResponseCachingSettings)
        ],
        new("signedin", "A signed-in user opens the home page, which isn't UserAgnostic. Which layers keep it?",
        [
            new("none", "None of them", true, "The page may carry the user's name, and even the device's caches serve everyone who signs in on it, so all three lifetimes are -1."),
            new("private", "Only their own browser and app memory", false, "A browser profile or a running app serves every user who signs in on it, so the policy turns the client lifetime off too."),
            new("keyed", "All four, each keyed by the user", false, "The edge and the browser key on the url alone; they can't tell users apart.")
        ]));

    public static readonly GuideStop Pages = new("pages", "Cached pages", BitIconName.Page, "Cached pages: antiforgery and streaming",
        "A pre-rendered page can only be shared when nothing in it is the caller's own: no antiforgery cookie, no culture cookie, no stream.",
        [
            new GuideText("ASP.NET Core asks for an antiforgery token on every page render, which writes `Cache-Control: no-cache, no-store` and a cookie. While a shared layer is on for the page, `SharedResponseCacheCompatibleAntiforgery` hands out the token without either, and App.razor leaves out the culture cookie, so the page can be cached. With no shared layer on, the page leaves with `no-cache, no-store`: on a page, `MaxAge` counts only while the edge or the output cache is on for it."),
            new GuideCode(ResponseCachingFacts.AntiforgeryTrade),
            new GuideCallout(true, "No server-posted form on a cached page", "The token a cached page hands out is tied to a cookie that was never sent, so a first-time visitor's form post fails with a 400. Nothing in the template posts a server-rendered form; a page that adds one (`@formname`, `AntiforgeryToken`) must not carry `[AppResponseCache]`."),
            new GuideText("While a shared layer is on for a page, App.razor turns streaming pre-rendering off (`IsStreamPrerenderingSuppressed`), since a streamed page can't be cached.")
        ],
        new("pagemaxage", "A page carries [AppResponseCache(MaxAge = 300)], and the deployment leaves both shared flags off. What does the browser keep?",
        [
            new("nothing", "Nothing: the page leaves with no-cache, no-store", true, "With no shared layer on, ASP.NET Core's antiforgery writes its own Cache-Control over the policy's max-age."),
            new("fivemin", "The page, for 5 minutes", false, "That's what the policy asked for, but on a page the antiforgery token rewrites it when no shared layer is on."),
            new("edge", "Nothing, but the CDN keeps it", false, "EnableCdnEdgeCaching is off, so the edge lifetime is -1 too.")
        ]));

    public static readonly GuideStop Shared = new("shared", "UserAgnostic", BitIconName.People, "UserAgnostic: who may share an answer",
        "A shared cache hands one response to everyone, so only an answer that is the same for every user may go there.",
        [
            new GuideText("When the caller is signed in, a page's HTML may carry their name, and an api's JSON may depend on their roles or tenant. Kept in the output cache or on the edge, it would be served to the next caller. So a signed-in request skips every layer, unless the endpoint says `UserAgnostic = true`."),
            new GuideCallout(true, "Set it only when the answer is identical for all users", "An endpoint marked `UserAgnostic` that adds the user's name, roles or tenant to its answer leaks them to other users through the shared caches."),
            new GuideText("The private caches are no more per-user than the shared ones. A browser profile and a running app serve everyone who signs in on that device: signing out and switching tenant are navigations inside the app, so its memory survives them, and the browser's cache outlives the app. So:"),
            new GuideList(
                "the in-memory cache keys on the user and the culture as well as the url (stop 8);",
                "a signed-in answer that isn't `UserAgnostic` gets no client lifetime either (stop 3);",
                "the browser's cache keys on the url alone, and nothing the server sends can add a dimension to it;",
                "`UserAgnostic` gates the two shared layers; it doesn't decide whether a private cache may hold the answer."),
            new GuideText("Pre-rendered pages are covered the same way: the values persisted into a page are keyed by the signed-in user, so when the edge hands a signed-in user a page rendered for an anonymous visitor, their client fetches its own data instead of reusing the page's."),
            new GuideCode(ResponseCachingFacts.PrerenderKey),
            new GuideText("The edge hands what it keeps to anyone who asks for the url, without checking a token. So an endpoint that requires authorization never gets an edge lifetime, `UserAgnostic` or not; the output cache runs after authorization, so it still keeps the answer."),
            //#if (multitenant == true)
            new GuideText("With tenants, one host serves several tenants' members, and a signed-in member's tenant comes from her token. The output cache adds that tenant to its key, but that's a `VaryByValues` entry, which never becomes a response header: the edge and the browser key on the url alone. So the app puts its member's tenant in the url of every GET it sends (`?_tenant=...`). After a refresh it puts the new token's tenant there, or none when the session is over."),
            new GuideCode(ResponseCachingFacts.TenantInUrl),
            new GuideText("The server answers such a url only to that tenant's signed-in members. Anyone else gets a 401, an expired token included, and the app refreshes its token and asks again. What the edge keeps under a url naming a tenant is that tenant's alone, so it keeps every lifetime."),
            new GuideCode(ResponseCachingFacts.TenantInUrlCheck),
            new GuideText("A request of a signed-in member that names no tenant, such as a page or an `<img>` the browser loads with her `access_token` cookie, asks for the url anonymous visitors ask for, so it gets no edge or client lifetime. Anyone can create a tenant of their own: signed in to it, they would ask for store-a.com's catalogue and plant their own products on the edge as store A's. An endpoint whose answer depends on nothing but the url, like `GetAttachment`, says `TenantAgnostic = true` and keeps its lifetimes."),
            new GuideCode(ResponseCachingFacts.TenantRules),
            //#endif
        ],
        new("wishlist", "Your products api returns each product with an InMyWishlist flag for the signed-in user. Should it be UserAgnostic?",
        [
            new("no", "No", true, "The answer differs per user; a shared cache would hand one user's flags to the next."),
            new("public", "Yes, the product list is public", false, "The list is, the flag isn't: one user's wishlist would reach everyone."),
            new("browser", "Yes, the browser keeps each user's copy apart", false, "The browser keys on the url alone, and UserAgnostic is about the shared caches anyway.")
        ]));

    public static readonly GuideStop Keys = new("keys", "Keys and Vary", BitIconName.Globe, "What tells two cached answers apart",
        "The output cache keys on the path, the query, the host, Origin, X-Origin, the app's version and a page's culture; the edge and the browser learn the same from the url and Vary.",
        [
            new GuideCode(ResponseCachingFacts.VaryRules),
            new GuideList(
                "`QueryKeys = \"*\"`: every query string is an entry of its own.",
                "`VaryByHost`: each host the app answers on.",
                "`Origin`: the CORS middleware runs before the output cache and echoes the caller's origin in `Access-Control-Allow-Origin`. Without the rule, the first caller's would be replayed to every other origin, and their browsers would reject it.",
                "`X-Origin`: the header a Blazor Hybrid or standalone WebAssembly client sends to say which web app url it runs under (`HttpRequestExtensions.GetWebAppUrl`), which can end up in the response.",
                "The app's version, with its commit in a Release build: in Redis an entry outlives a deployment, and the new version may render the same url differently. The edge doesn't know the version, so the deploy workflow purges it.",
                "Culture, for pages only: a page's text is translated and its direction flips, while an api answer carries data the client formats itself, so the api isn't split once per language."),
            new GuideText("The response tells shared caches the same with `Vary: Origin, X-Origin`."),
            new GuideCallout(true, "A CDN may ignore Vary", "Cloudflare keys every cached response on `Origin` by itself, but considers the rest of `Vary` only when the zone has a Cache Rules Vary setting. Give it `accept-encoding` and `x-origin` on Normalize values, and Normalize values as its default too. Leave `origin` out: Cloudflare refuses it there, and it's in the key already. Don't make Bypass caching the default: a response whose `Vary` names a header the setting doesn't list is then never cached, and the static files' `Vary: Content-Encoding` and the app's `Vary: Origin` are such headers. Without the setting, the edge keeps one copy per url and hands it to callers of every `X-Origin`. Configure it before turning `EnableCdnEdgeCaching` on."),
            new GuideText("The edge and the browser can't vary on `Accept-Language` or a cookie either: Cloudflare offers that only on its Enterprise plan (AWS CloudFront allows it on any account; Azure Front Door drops the header when caching is on). So pages are cached by a url that carries their culture. Server.Web's `UseCultureUrlRedirection` 302s every page request whose url doesn't start with its culture onto `/{culture}/...`, taking the culture from the `culture` query string, the `{culture?}` route value, the culture cookie, then `Accept-Language`. The url alone then names the language, and the page can be cached on the edge and in the browser."),
            new GuideCode(ResponseCachingFacts.CultureRedirect),
            new GuideList(
                "The redirect itself depends on the caller, so it is `no-store`.",
                "A page url that still names no culture, like the service worker's `no-prerender` app-shell request, or any page once a deployment removes the redirection, gets no edge or client lifetime, as a backstop. The output cache doesn't mind: it varies by culture itself.",
                "A project built with invariant globalization has one language: no redirect, and no culture in any key.")
        ],
        new("vary", "You turn on EnableCdnEdgeCaching but skip the zone's Vary setting. What goes wrong?",
        [
            new("one", "The edge keeps one copy per url and hands it to callers of every X-Origin", true, "Without the setting Cloudflare ignores X-Origin in Vary, so one app's answer reaches the others."),
            new("bypass", "The edge refuses to cache anything", false, "That's what a Bypass default does, not a missing setting."),
            new("language", "Visitors get pages in the wrong language", false, "The culture is in the url, so the edge never mixes languages.")
        ]));

    public static readonly GuideStop Purge = new("purge", "Purging", BitIconName.Tag, "Purging: one tag per path",
        "When data changes, purge the paths that show it: both shared layers drop every copy kept under that path's tag.",
        [
            new GuideText("Data that changes leaves the pages and apis showing it stale until their lifetime ends, unless you purge them. `ResponseCacheService` purges the two layers the server can reach. For an entity of your own, purge every path whose body shows it: its page, its api, the lists it appears in."),
            new GuideText("What a change makes stale is a row in the database, saved with the change, and one job purges all of them: at once when somebody is waiting for the change, and every 5 minutes for the rest."),
            //#if (cloudflare != true)
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideCallout(false, "Without the cloudflare option", "This project was created without the `cloudflare` option, so a purge reaches the output cache only: nothing purges a CDN in front of the app. Edge-cache only what may stay stale for its whole lifetime, or create the project with that option."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideCode(ResponseCachingFacts.Purge),
            new GuideCode(ResponseCachingFacts.PurgeBatch),
            new GuideList(
                "A purge that fails never fails the change, and it isn't lost: its rows stay until every cache confirms, and the next run takes them.",
                "`PurgeCacheTags` is for a change that is already saved. To save both together, call `dbContext.PurgeOnceSaved` before your own `SaveChangesAsync`, then `PurgeNow` when the change can't wait 5 minutes."),
            new GuideText("Each cached copy is tagged with its bare path: no culture, no query string. The output cache keeps it in the entry's tags; the edge gets it in a `Cache-Tag` header, which Cloudflare reads and strips before the response reaches the visitor. One page is many copies, and they all share one tag:"),
            new GuideVisual(ResponseCachingVisuals.Tags),
            new GuideCode(ResponseCachingFacts.CacheTag),
            new GuideList(
                "`GetUrlWithoutCulture()` drops the culture, both the `/fa-IR/` segment and a `?culture=`, and `AbsolutePath` drops the query string. Were the tag the full url, every language and tracking-parameter copy would stay stale, and the purging code would have to list cultures and query strings it can't know.",
                "A tag is printable ASCII without spaces, in a comma separated header: `CreateCacheTag` percent-encodes through `Uri` (a route like `/محصول/5` too), encodes the comma `Uri` leaves alone, and lowercases, since tags are case-insensitive. Doing it twice changes nothing, so the same method serves the policy, which hands it an escaped path, and a `PurgeCache` caller typing one by hand.",
                "The path you purge must match the request path exactly, route values included; its query string doesn't matter."),
            new GuideText("`CacheTagTemplate` tags by something other than the path. An attachment is tagged `Attachment-{attachmentId}`, so every kind and every `?v=` of it goes with one purge:"),
            new GuideCode(ResponseCachingFacts.AttachmentGet),
            new GuideCode(ResponseCachingFacts.AttachmentPurge),
            //#if (module == "Admin" || module == "Sales")
            new GuideText("Products change all day, each new rating included, and a purge for every change would pass the CDN's limit of requests. So they wait for the job's next run, which purges the tags of all that changed in 5 minutes together, 100 to a request. A product has one tag for its page, its data and its reviews. A new price or name clears every product's page, since each shows other products too; a rating clears only its own product's page and the lists."),
            new GuideCode(ResponseCachingFacts.ProductTags),
            //#endif
            //#if (module == "Admin")
            new GuideText("Invalidate cache on the product's form is the way past the wait:"),
            new GuideCode(ResponseCachingFacts.ProductUpdate),
            //#endif
            //#if (multitenant == true)
            new GuideText("A tenant's logo, color and settings show on every page, so a change to one can't name the paths. Each copy also carries a tag of whose it is: the tenant of a signed-in caller, else the host the visitor came by, and its sub-domain. One purge then drops every page of that tenant and leaves the others' cached:"),
            new GuideCode(ResponseCachingFacts.PurgeTenant),
            //#endif
            new GuideText("Another CDN in front of the app honors `s-maxage` and `Vary` the same way, but nothing here purges it."),
            //#if (cloudflare == true)
            new GuideText("On the CDN it's Cloudflare's [purge by cache-tag](https://developers.cloudflare.com/cache/how-to/purge-cache/purge-by-tags/), on every plan including Free since 2025. Against a purge by url:"),
            new GuideTable(["", "A purge by url", "A purge by tag, as here"],
            [
                ["Query strings", "only the exact url, so `/terms?utm_source=x` survives", "every query string of the path, at once"],
                ["Cultures", "only the url as written, so `/fa-IR/terms` survives a purge of `/terms`", "every culture of the path, at once"],
                ["Hostnames", "one url per domain, each listed and purged", "every hostname of the zone, at once"],
                ["Api calls per purge", "one per batch of domain and path", "one per zone, up to 100 tags each"]
            ]),
            new GuideText("That last row matters on the Free plan, whose purge limit is 5 requests per minute per account."),
            new GuideCode(ResponseCachingFacts.CloudflarePurge),
            new GuideList(
                "It runs only once `Cloudflare:ApiToken` and `ZoneIds` are set. One zone covers all of its hostnames: list several only for domains in different Cloudflare zones.",
                "It reads Cloudflare's `success` flag, not only the status code: a purge that quietly did nothing would leave the page stale until it expires.",
                "The `cloudflare` health check purges a tag nothing carries, proving the token may purge; `/health` reports it Degraded until the token and zone are set."),
            new GuideCode(ResponseCachingFacts.CloudflareSettings),
            //#endif
            new GuideCallout(false, "Neither private cache can be purged", "A purge reaches the CDN edge and the output cache only. What the browser and the in-memory cache hold stays for its `MaxAge`: stop 9 is how to update it anyway.")
        ],
        new("slug", "Posts are cached at /blog/{slug}. After an edit you call PurgeCache($\"/blog/{post.Id}\"), and readers still see the old post. Why?",
        [
            new("path", "The purged path isn't the request path: the url carries the slug", true, "The tag is the request's own path, so the purge must name /blog/{slug}."),
            new("query", "The query string variants weren't purged", false, "Every query string of a path shares its tag and goes with it."),
            new("culture", "The Persian copy needs a purge of its own", false, "The tag has no culture in it: one purge clears every language.")
        ]));

    public static readonly GuideStop Client = new("client", "In-memory", BitIconName.Devices3, "The client's in-memory cache: instant pages",
        "CacheDelegatingHandler keeps every api answer that has a max-age in the app's memory and hands it back before any await.",
        [
            new GuideText("`CacheDelegatingHandler` sits in the client's `HttpClient` pipeline. A GET answered with a `max-age` is kept in the app's memory whole: its bytes, status and headers. The next identical request is answered from there synchronously, so no spinner, shimmer or skeleton ever shows: open a page, move on, come back, and it's there at once."),
            new GuideCode(ResponseCachingFacts.Handler),
            new GuideList(
                "Only outside Development, and only where the client runs in the browser or a Blazor Hybrid app: the web app, Android, iOS, macOS, Windows and Linux alike, not Blazor Server or pre-rendering.",
                "It lives as long as the app runs and is gone when it closes. The browser's own cache keeps going across restarts, but it is asynchronous, so a loading state flashes.",
                "Each entry is charged its length against the memory budget (stop 10)."),
            new GuideCode(ResponseCachingFacts.CacheKey),
            new GuideText("The key holds the user and the culture as well as the method and url: the cache outlives a sign-out, and the token and `Accept-Language` are added by handlers below this one, so the url alone can't tell users or languages apart."),
            //#if (multitenant == true)
            new GuideText("Signed in, the user part is the user's id and their tenant's, so switching tenant doesn't hand back another tenant's answers."),
            //#endif
            new GuideCallout(false, "Why going back home may still show a loading state", "The home page's first load reads its data from the pre-rendered state, without an http request, so the handler has nothing to keep. Coming back to it fetches, and caches, for the first time.")
        ],
        new("devskeleton", "Running the app on your machine, you go back to a page and its skeleton shows again. Why?",
        [
            new("development", "The client cache is off in Development", true, "Both the policy and the handler turn it off there, so you see fresh data while you work."),
            new("nomaxage", "The api has no MaxAge", false, "That would do it in Production too, but in Development it's off whatever MaxAge says."),
            new("browser", "The browser's cache answered instead", false, "The handler runs first, before the browser, and it's the one that's off in Development.")
        ]));

    public static readonly GuideStop Busting = new("busting", "Cache-busting", BitIconName.Refresh, "Cache-busting: a new url for new data",
        "What a browser or the app's memory holds can't be purged, so give changed content a new url.",
        [
            new GuideText("For content you want cached long and updated the moment it changes, like images, put the entity's `Version` in its url. A saved change is a new url, which every cache treats as a new resource and fetches."),
            new GuideCode(ResponseCachingFacts.ProfileImageUrl),
            //#if (module == "Admin" || module == "Sales")
            new GuideText("A product has several pictures, and each upload gets an id of its own, which does the same without a `?v=`: a replaced picture is another id, so another url."),
            new GuideCode(ResponseCachingFacts.ProductImageUrl),
            //#endif
            new GuideList(
                "`Version` changes with every save: the `long` that guards concurrent edits on the project's entities, Identity's `ConcurrencyStamp` on users. Uploading a profile image updates the user, so its url changes.",
                "On the edge, the attachment's `CacheTagTemplate` still purges every `?v=` of it at once (stop 7).",
                "It fits images, documents and anything else worth caching aggressively that must update at once.")
        ],
        new("avatar", "A user uploads a new avatar, but their browser keeps the old one for a week. What fixes it for good?",
        [
            new("version", "Put ?v={Version} in the image's url", true, "The upload changes the Version, so the browser asks for a url it has never seen."),
            new("purge", "Purge the attachment after the upload", false, "That clears the edge; the week-long copy is in the browser, which no purge reaches."),
            new("shared", "Lower its SharedMaxAge", false, "SharedMaxAge is the shared layers'; the browser keeps MaxAge.")
        ]));

    public static readonly GuideStop Memory = new("memory", "Memory and Redis", BitIconName.Database, "One memory budget, FusionCache and Redis",
        "The server's output cache and a client's kept answers live in a memory cache bounded in bytes; FusionCache stores the output cache, alone or with Redis.",
        [
            new GuideText("Each process, the server and every client app, has one `IMemoryCache`: `AppMemoryCache`, bounded by `MemoryCache:SizeLimit` in `Shared/appsettings.json`. On the server it holds the output cache's bodies and FusionCache's entries; in a client app, the answers `CacheDelegatingHandler` keeps."),
            new GuideCode(ResponseCachingFacts.MemoryCacheSettings),
            new GuideText("The unit is bytes, not entries, and each kind of entry is charged differently:"),
            new GuideTable(["Entry", "Charged", "Set by"], ResponseCachingFacts.MemoryCharges),
            new GuideList(
                "The 4 KB estimate is generous on purpose: charging an entry too much only means fewer fit, while too little lets the cache outgrow its limit. 256 MB holds about 65,000 such entries, minus the bodies.",
                "Counted in entries, one big page or file would cost one unit and could eat a budget sized for tens of thousands of small ones, or be refused once it's full, turning output caching off without an error anywhere.",
                "That's why a file response sets `SkipOutputCache`: a few multi-megabyte downloads would push every pre-rendered page out. The edge is where those bytes belong.",
                "Code that passes its own options to `IMemoryCache.Set` must set `Size`, as `CacheDelegatingHandler` does: the 4 KB fallback doesn't apply to an options object, and the write throws."),
            new GuideCallout(true, "SizeLimit ships to every app", "`Shared/appsettings.json` goes into the clients too: raise the limit for the server and the WebAssembly and Blazor Hybrid apps' cache on a phone may grow as far."),
            new GuideText("FusionCache is the output cache's store, and caches your own data through `IFusionCache`: query results, computed values. Both use the same entries and the same backends: memory alone, or memory with Redis behind it."),
            new GuideCode(ResponseCachingFacts.FusionCache),
            new GuideText("Auto-clone is on in Development only: a read hands out a copy, not the cached instance, so code that changes what it read breaks on your machine the same way it would once values come back from Redis. It costs a copy per read, every output cache hit included, so Production skips it."),
            //#if (redis == true)
            new GuideText("The project runs two Redis instances, each set up for what it holds:"),
            new GuideTable(["Instance", "Set up", "Holds"],
            [
                ["`redis-cache`", "no persistence: no snapshots, no append-only file; evicts the least recently used keys once a memory limit is set", "FusionCache's second level, behind each server's memory, and its backplane, the channel that tells every server to drop an entry one of them changed; the SignalR backplane too"],
                ["`redis-persistent`", "append-only file synced on every write; never evicts, raises an error when full", "Hangfire's jobs and the distributed locks"]
            ]),
            new GuideText("Kept apart, the cache runs fast without writing to disk, while what can't be rebuilt survives a restart. Losing `redis-cache` costs only speed: its health check reports Degraded and FusionCache keeps serving from memory."),
            new GuideCode(ResponseCachingFacts.RedisConnections),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("This project was created without the `redis` option: FusionCache keeps everything in each server's own memory, Hangfire keeps its jobs in the database and locks are files, which suits a single server. The `redis` option adds an ephemeral Redis for FusionCache and SignalR, and a persistent one for Hangfire and the locks."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
        ],
        new("sizelimit", "You raise MemoryCache:SizeLimit to 2 GB because the server has room. What else changes?",
        [
            new("clients", "The apps' in-process cache on phones and in browsers may grow to 2 GB too", true, "The limit lives in Shared/appsettings.json, which every client ships with."),
            new("nothing", "Nothing: it's a server setting", false, "Shared/appsettings.json is read by the server and by every client app."),
            new("entries", "Eight times as many entries fit, whatever their size", false, "The budget is in bytes: how many fit depends on how big they are.")
        ]));

    public static readonly GuideStop Headers = new("headers", "Read the headers", BitIconName.Search, "Reading what happened to a response",
        "App-Cache-Response says what the policy gave each layer; Cache-Control, Vary and Cache-Tag say what the caches on the way were told.",
        [
            new GuideText("Every response the policy handled carries `App-Cache-Response`: the lifetime it gave each layer, in seconds. CORS exposes it, so a client on another origin can read it too. Open the browser's Network tab:"),
            new GuideCode(new GuideExcerpt("A response in the Network tab", ResponseCachingFacts.HeadersSample, [1, 4])),
            new GuideList(
                "`max-age=300`: the browser and the in-memory cache, 5 minutes.",
                "`s-maxage=3600`: the CDN edge, an hour; the output cache's hour shows in `App-Cache-Response`.",
                "`public`: shared caches may keep it.",
                "`Vary`: the request headers a shared cache must add to its key.",
                "`Cache-Tag`: what the edge copy is purged by. It's there only when the edge is on for the request, and you see it only calling the server directly: Cloudflare strips it.",
                "`-1`: that layer was off for this request, by one of stop 3's rules."),
            new GuideText("The policy writes them this way:"),
            new GuideCode(ResponseCachingFacts.Headers),
            new GuideList(
                "Nothing left: `Cache-Control: private`, so no shared cache on the way stores it.",
                "A client lifetime and no edge: `private` with `max-age`. An edge lifetime: `public` with `s-maxage`, and a `Cache-Tag` (stop 7).",
                "The output cache entry gets the same tag, and its lifetime as its expiry.",
                "A page with no shared layer on leaves with antiforgery's `no-cache, no-store` instead (stop 4)."),
            new GuideText("A response is kept nowhere unless it is a `200 OK` that hands out no cookie, the culture cookie aside, since the caches vary by culture anyway. Otherwise a 404 for a product created a minute later would live on the edge for days, and one caller's cookies would be replayed to everybody else. An `OnStarting` callback downgrades `Cache-Control` to `no-store, private` and drops `Cache-Tag` for browsers and CDNs, and `ServeResponseAsync` clears `AllowCacheStorage` for the output cache. On a response a shared cache keeps, the same callback writes the policy's `Cache-Control` back: Blazor writes `no-store` over it on every page with a Server or Auto component, for a circuit ticket that expires 5 minutes after the page is rendered, and the app's tickets never expire (`NonExpiringCircuitTickets` in Server.Web)."),
            new GuideCode(ResponseCachingFacts.NotCacheable),
            new GuideText("On the client, each api call's log records `MemoryCacheStatus`: `HIT` when the in-memory cache answered, `MISS` when it kept a fresh answer, `DYNAMIC` otherwise."),
            new GuideText("Ask your own question at [bitplatform.dev/ask](https://bitplatform.dev/ask).")
        ],
        new("nostore", "App-Cache-Response says Output:3600,Edge:3600,Client:300, yet Cache-Control is no-store, private. What happened?",
        [
            new("status", "The response wasn't a 200 OK, or set a cookie", true, "The OnStarting callback downgrades any response that can't be cached, after App-Cache-Response was written."),
            new("signedin", "The caller was signed in", false, "Then App-Cache-Response would show -1 for every layer."),
            new("cdn", "Cloudflare rewrote it", false, "The server sent it that way; Cloudflare strips Cache-Tag, it doesn't change Cache-Control to no-store.")
        ]));

    public static readonly GuideStop Cases = new("cases", "Case by case", BitIconName.Table, "Which caches keep it, case by case",
        "A pre-rendered page and a JSON api answer, side by side: who asks, in which language, for which tenant, and what comes back.",
        [
            new GuideText("The rules of the stops before, at work on two of the project's endpoints: the Terms page, `[AppResponseCache(SharedMaxAge = 3600 * 24 * 7, MaxAge = 60 * 5)]`, and NuGet's download counts, `[AppResponseCache(MaxAge = 3600 * 24, UserAgnostic = true)]`. The deployment has both shared flags on and isn't Development, unless a case says otherwise."),
            new GuideVisual(ResponseCachingVisuals.Cases),
            new GuideList(
                "A page and an api answer part ways on language: a page is kept once per language, an api answer once for all of them, so an api sends data the client formats, never text in the caller's language.",
                "They part ways on sign-in too: no page of the project is UserAgnostic, while an api whose answer is the same for everyone says so and stays cached for members.",
                "The page is asked for only on a full load. Then the app moves between pages itself and asks only the api, so it's the api answers the caches serve most.")
        ],
        new("localized", "Your products api returns each name in the caller's language, and it's UserAgnostic. What goes wrong?",
        [
            new("mixed", "Every language gets the names in the language of whoever asked first", true, "An api answer is kept once for all languages: its url names none, and the output cache varies only a page by culture."),
            new("url", "Nothing: the culture is in the url", false, "A page's url carries the culture; an api's doesn't."),
            new("memory", "Only the app's memory mixes them", false, "The app's memory is the one layer that keys on the culture; the browser, the edge and the output cache don't.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Layers, Attribute, Policy, Pages, Shared, Keys, Purge, Client, Busting, Memory, Headers, Cases];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.SpeedHigh, "Four layers: the app's memory, the browser, the CDN edge and the output cache. Only the last two can be purged."),
        new(BitIconName.Code, "[AppResponseCache] on a page, an action or a minimal api with CacheOutput(\"AppResponseCachePolicy\"): MaxAge for the device, kept short, SharedMaxAge for the shared layers."),
        new(BitIconName.Settings, "The policy switches layers off per request: the two flags, Development, a signed-in caller, a missing culture, crawlers."),
        new(BitIconName.Page, "A cached page hands out no antiforgery or culture cookie and doesn't stream; with no shared layer on, its MaxAge is lost to no-cache, no-store."),
        new(BitIconName.People, "UserAgnostic only when every user gets the same answer; a signed-in answer otherwise stays out of every cache."),
        new(BitIconName.Globe, "Origin, X-Origin and the culture in the url tell copies apart; set Cloudflare's Vary rule before turning the edge on."),
        new(BitIconName.Tag, "Purge the request's bare path after a save: one tag clears every culture and query string, in the output cache and on the edge."),
        new(BitIconName.Devices3, "The client keeps max-age answers in memory, keyed by user and culture, and answers instantly; not in Development."),
        new(BitIconName.Refresh, "What sits on devices can't be purged: put ?v={Version} in the url of what must update at once."),
        new(BitIconName.Database, "One byte-bounded memory cache per process, SizeLimit shared with the clients; FusionCache stores it, with Redis when the project has it."),
        new(BitIconName.Search, "App-Cache-Response shows each layer's lifetime; a response that isn't a 200, says no-store or sets a cookie is never cached, whatever it announced."),
        new(BitIconName.Table, "A page is kept once per language and never for a signed-in user; an api answer once for every language, and for members too when it's UserAgnostic.")
    ];
}
