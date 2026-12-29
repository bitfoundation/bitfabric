//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ResponseCaching;

/// <summary>A layer a response can be cached in, from the closest to the user to the server, and what sets and clears it.</summary>
public sealed record CacheLayer(string Name, string Where, string Speed, string Lives, bool Purgeable, string ControlledBy, string BestFor);

/// <summary>
/// An endpoint of the project that carries [AppResponseCache], with its values as the code has them (-1 when unset), for the
/// calculator that works out what the policy does with them.
/// </summary>
/// <param name="AskedWithTenant">Asked by the app, whose GETs name a signed-in member's tenant in the url, rather than by the browser itself.</param>
/// <param name="TenantAgnostic">The answer depends on nothing but the url, whoever's tenant asks.</param>
public sealed record CacheEndpoint(string Key, string Name, string Attribute, string Tag, bool IsPage, int MaxAge, int SharedMaxAge, bool UserAgnostic = false, bool SkipOutputCache = false,
    bool AskedWithTenant = false, bool TenantAgnostic = false);

/// <summary>
/// What the caches do with one kind of answer in a case: what is asked for, by whom, each layer's lifetime in the order of
/// <see cref="ResponseCachingFacts.Layers"/> (null when the policy turns it off, empty when the answer never passes that
/// layer), and why, in a line.
/// </summary>
public sealed record CacheCaseAnswer(string Code, string Note, string?[] Layers, string Why);

/// <summary>A case the policy tells apart, and what it does with a pre-rendered page and with a JSON api answer.</summary>
public sealed record CacheCase(string Name, CacheCaseAnswer Page, CacheCaseAnswer Api);

/// <summary>A url a page is cached under, and why it is an entry of its own.</summary>
public sealed record CacheTagVariant(string Url, string Why);

/// <summary>
/// What the Response Caching board shows, read from the code it points at: the attribute, the policy that turns it into
/// lifetimes and headers, the service that purges, the client's in-memory cache and the memory they share. Parts that only
/// exist with the cloudflare, multitenant, redis or a module option are shown only there.
/// </summary>
public static class ResponseCachingFacts
{
    public const string AttributeFile = "src/Shared/Infrastructure/Attributes/AppResponseCacheAttribute.cs";
    public const string PolicyFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Services/AppResponseCachePolicy.cs";
    public const string ServiceFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/ResponseCacheService.cs";
    public const string HandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/CacheDelegatingHandler.cs";
    public const string HomePageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Home/HomePage.razor";
    public const string TermsPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/TermsPage.razor";
    public const string WebExtensionsFile = "src/Server/Boilerplate.Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs";
    public const string ApiMiddlewaresFile = "src/Server/Boilerplate.Server.Api/Program.Middlewares.cs";
    public const string WebMiddlewaresFile = "src/Server/Boilerplate.Server.Web/Program.Middlewares.cs";
    public const string StatisticsControllerFile = "src/Server/Boilerplate.Server.Api/Features/Statistics/StatisticsController.cs";
    public const string AttachmentControllerFile = "src/Server/Boilerplate.Server.Api/Features/Attachments/AttachmentController.cs";
    public const string HttpContextExtensionsFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/HttpContextExtensions.cs";
    public const string AntiforgeryFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Services/SharedResponseCacheCompatibleAntiforgery.cs";
    public const string AppRazorFile = "src/Server/Boilerplate.Server.Web/Components/App.razor.cs";
    public const string PrerenderStateFile = "src/Client/Boilerplate.Client.Web/Infrastructure/Services/WebClientPrerenderStateService.cs";
    public const string UserDtoFile = "src/Shared/Features/Identity/Dtos/UserDto.cs";
    public const string AppMemoryCacheFile = "src/Shared/Infrastructure/Services/AppMemoryCache.cs";
    public const string SharedAppSettingsFile = "src/Shared/appsettings.json";
    public const string ApiAppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string ServerSharedSettingsFile = "src/Server/Boilerplate.Server.Shared/ServerSharedSettings.cs";
    public const string ServerBuilderFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs";

    public static readonly CacheLayer[] Layers =
    [
        new("Client in-memory cache", "the app's own memory, in CacheDelegatingHandler", "microseconds, synchronous: no spinner, no skeleton", "as long as the app runs, across every user who signs in on it", false, "MaxAge", "going back to a page the app already loaded"),
        new("Browser HTTP cache", "the browser's own cache", "milliseconds, asynchronous: a loading state flashes", "across sessions and restarts of the browser", false, "MaxAge", "coming back to the app after closing it"),
        new("CDN edge cache", "the CDN's servers nearest the user, Cloudflare for one", "about 10-50 ms", "shared by every visitor of the url", true, "SharedMaxAge", "public content read by many people worldwide"),
        new("ASP.NET Core output cache", "the server, in memory or Redis through FusionCache", "about 50-100 ms", "shared by every caller of the url", true, "SharedMaxAge", "pre-rendered pages and api responses")
    ];

    public static readonly CacheEndpoint[] Endpoints =
    [
        new("home", "Home page", "[AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5)]", "/", IsPage: true, MaxAge: 300, SharedMaxAge: 86400),
        new("terms", "Terms page", "[AppResponseCache(SharedMaxAge = 3600 * 24 * 7, MaxAge = 60 * 5)]", "/terms", IsPage: true, MaxAge: 300, SharedMaxAge: 604800),
        new("sitemap", "/sitemap.xml", "[AppResponseCache(SharedMaxAge = 3600 * 24 * 7)]", "/sitemap.xml", IsPage: false, MaxAge: -1, SharedMaxAge: 604800),
        new("stats", "StatisticsController.GetNugetStats", "[AppResponseCache(MaxAge = 3600 * 24, UserAgnostic = true)]", "/api/v1/statistics/getnugetstats/bit.blazorui", IsPage: false, MaxAge: 86400, SharedMaxAge: -1, UserAgnostic: true, AskedWithTenant: true),
        new("attachment", "AttachmentController.GetAttachment", "[AppResponseCache(MaxAge = 3600 * 24 * 7, UserAgnostic = true, SkipOutputCache = true, ...)]", "attachment-6f9619ff-8b86-d011-b42d-00c04fc964ff", IsPage: false, MaxAge: 604800, SharedMaxAge: -1, UserAgnostic: true, SkipOutputCache: true, TenantAgnostic: true)
    ];

    //#if (multitenant == true)
    /// <summary>A signed-in caller of a multi-tenant project always carries its tenant: a request of hers that doesn't name it in the url keeps no edge or client lifetime.</summary>
    public const bool SignedInCarriesTenant = true;
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const bool SignedInCarriesTenant = false;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    private const string StatsRequest = "GET /api/v1/Statistics/GetNugetStats/bit.blazorui";
    //#if (multitenant == true)
    private const string MemberStatsRequest = StatsRequest + "?_tenant=...";
    private const string MemberStatsNote = "signed in; the app names their tenant in the url";
    private const string MemberStatsWhy = "UserAgnostic, with their tenant in the url: every layer keeps it, the output cache one copy per tenant.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    private const string MemberStatsRequest = StatsRequest;
    private const string MemberStatsNote = "signed in";
    private const string MemberStatsWhy = "UserAgnostic: everyone gets the same numbers, so being signed in changes nothing.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>
    /// The cases the policy tells apart, on the Terms page and on NuGet's download counts, on a deployment with both shared
    /// flags on and outside Development, unless a case says otherwise.
    /// </summary>
    public static readonly CacheCase[] Cases =
    [
        new("An anonymous visitor",
            new("GET /en-US/terms", "", ["", "5 min", "7 days", "7 days"], "Nothing in it is the visitor's own, so every layer on its way keeps it."),
            new(StatsRequest, "", ["1 day", "1 day", "1 day", "1 day"], "No SharedMaxAge, so the edge and the output cache take MaxAge's day too.")),
        new("Another language",
            new("GET /fa-IR/terms", "", ["", "5 min", "7 days", "7 days"], "A copy of its own in each layer: the url names the language, and the output cache varies by it too."),
            new(StatsRequest, "from the app in Persian", ["1 day", "1 day", "1 day", "1 day"], "One copy for every language on the way: only the app's memory keeps one per language.")),
        new("A page url without its language",
            new("GET /?no-prerender", "the service worker's app shell", ["", null, null, "1 day"], "The url doesn't say which language it holds: only the output cache, which varies by it, keeps it."),
            new(StatsRequest, "", ["1 day", "1 day", "1 day", "1 day"], "An api url names no language and needs none: its answer is the same in every one.")),
        new("Signed in",
            new("GET /en-US/terms", "signed in", ["", null, null, null], "Not UserAgnostic: the page may carry their name, so nothing keeps it, their own browser included."),
            new("GET /api/minimal-api-sample/{routeParameter}", "signed in; not UserAgnostic", [null, null, null, null], "The answer may be theirs alone, so it leaves with Cache-Control: private.")),
        new("Signed in, on a UserAgnostic endpoint",
            new("GET /en-US/terms", "signed in", ["", null, null, null], "No page of the project is UserAgnostic: a pre-rendered page may carry the user's name."),
            new(MemberStatsRequest, MemberStatsNote, ["1 day", "1 day", "1 day", "1 day"], MemberStatsWhy)),
        //#if (multitenant == true)
        new("A member's request that names no tenant",
            new("GET /en-US/terms", "with their access_token cookie", ["", null, null, null], "A page's url never names a tenant, and a signed-in page is kept nowhere anyway."),
            new(StatsRequest, "opened by the browser itself, with their cookie", ["", null, null, "1 day"], "It's the url anonymous visitors of the host ask for: only the output cache, keyed by their tenant, keeps it.")),
        //#endif
        new("Behind sign-in",
            new("GET /en-US/settings", "signed in; it has no [AppResponseCache]", ["", null, null, null], "The project caches no page behind sign-in: what it shows is the user's own."),
            new("[AppResponseCache(MaxAge = 3600 * 24, UserAgnostic = true)]", "an action without [AllowAnonymous], signed in", ["1 day", "1 day", null, "1 day"], "The edge would hand it to anyone, with no token; the output cache runs after authorization.")),
        new("A crawler or Lighthouse",
            new("GET /en-US/terms", "Googlebot, or Lighthouse's audit", ["", null, null, null], "It gets the page without its scripts, which no one else may; with no shared layer, antiforgery's no-store takes the browser's too."),
            new(StatsRequest, "a crawler", ["", "1 day", "1 day", "1 day"], "An api gives every caller the same bytes, so a crawler is served from the caches like anyone.")),
        new("An error, or a cookie",
            new("HTTP 404", "or any answer that sets a cookie", ["", null, null, null], "Only a 200 OK that hands out no cookie is kept, the culture cookie aside."),
            new("HTTP 404", "or any answer that sets a cookie", [null, null, null, null], "A 404 kept on the edge would outlive the product created a minute later.")),
        new("Both shared flags off",
            new("GET /en-US/terms", "as a new project ships", ["", null, null, null], "No shared layer on, so antiforgery's no-cache, no-store takes the 5 minutes too."),
            new(StatsRequest, "as a new project ships", ["1 day", "1 day", null, null], "Only the client lifetime works until a deployment turns a flag on.")),
        new("Development",
            new("GET /en-US/terms", "on your machine", ["", null, null, null], "Development turns the client lifetime off, and the shared flags ship off."),
            new(StatsRequest, "on your machine", [null, null, null, null], "Nothing keeps it, so you see every change at once."))
    ];

    public static readonly GuideExcerpt Attribute = new(AttributeFile, """
        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
        public class AppResponseCacheAttribute : Attribute
        {
            public int MaxAge { get; set; } = -1;

            public int SharedMaxAge { get; set; } = -1;

            public bool SkipOutputCache { get; set; }

            public string? CacheTagTemplate { get; set; }

            public string? SharedCacheTag { get; set; }

            public bool UserAgnostic { get; set; }
        }
        """, [4, 6, 8, 10, 12, 14]);

    public static readonly GuideExcerpt HomePage = new(HomePageFile, """
        @attribute [Route(PageUrls.Home)]
        @attribute [Route("{culture:nonfile?}" + PageUrls.Home)]
        @attribute [AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5)]
        @inherits AppPageBase
        """, [3]);

    public static readonly GuideExcerpt TermsPage = new(TermsPageFile, """
        @attribute [AppResponseCache(SharedMaxAge = 3600 * 24 * 7, MaxAge = 60 * 5)]
        """, [1]);

    public static readonly GuideExcerpt Sitemap = new(WebExtensionsFile, """
        app.MapGet("/sitemap_index.xml", [AppResponseCache(SharedMaxAge = 3600 * 24 * 7)] async (context) =>
        {
            // ... writes the sitemap index
        }).CacheOutput("AppResponseCachePolicy").WithTags("Sitemaps");
        """, [1, 4]);

    public static readonly GuideExcerpt MinimalApiSample = new(ApiMiddlewaresFile, """
        app.MapGet("/api/minimal-api-sample/{routeParameter}", [AppResponseCache(MaxAge = 3600 * 24)] (string routeParameter, [FromQuery] string queryStringParameter) => new
        {
            RouteParameter = routeParameter,
            QueryStringParameter = queryStringParameter
        }).WithTags("Test").CacheOutput("AppResponseCachePolicy").ExcludeFromDescription();
        """, [1, 5]);

    public static readonly GuideExcerpt Statistics = new(StatisticsControllerFile, """
        [AllowAnonymous]
        [HttpGet("{packageId}")]
        [AppResponseCache(MaxAge = 3600 * 24, UserAgnostic = true)]
        public async Task<NugetStatsDto> GetNugetStats(string packageId, CancellationToken cancellationToken)
        """, [3]);

    public static readonly GuideExcerpt Pipeline = new(WebMiddlewaresFile, """
        app.MapControllers()
           .RequireAuthorization()
           .CacheOutput("AppResponseCachePolicy");

        var blazorApp = app.MapRazorComponents<Components.App>()
            .CacheOutput("AppResponseCachePolicy")
            // ...
        """, [3, 6]);

    public static readonly GuideExcerpt BothUnset = new(HttpContextExtensionsFile, """
        var att = context.GetEndpoint()?.Metadata.OfType<AppResponseCacheAttribute>().LastOrDefault();

        if (att?.MaxAge == -1 && att?.SharedMaxAge == -1)
            throw new InvalidOperationException("Invalid configuration: Both MaxAge and SharedMaxAge are unset. ...");
        """, [3, 4]);

    public static readonly GuideExcerpt Ttls = new(PolicyFile, """
        var sharedMaxAge = responseCacheAtt.SharedMaxAge == -1 ? responseCacheAtt.MaxAge : responseCacheAtt.SharedMaxAge;

        var clientCacheTtl = responseCacheAtt.MaxAge;
        var edgeCacheTtl = sharedMaxAge;
        var outputCacheTtl = sharedMaxAge;

        if (settings.ResponseCaching?.EnableCdnEdgeCaching is false)
            edgeCacheTtl = -1;
        if (settings.ResponseCaching?.EnableOutputCaching is false)
            outputCacheTtl = -1;
        if (responseCacheAtt.SkipOutputCache)
            outputCacheTtl = -1;
        if (env.IsDevelopment())
            clientCacheTtl = -1;

        if (context.HttpContext.User.IsAuthenticated() && responseCacheAtt.UserAgnostic is false)
        {
            edgeCacheTtl = -1;
            outputCacheTtl = -1;
            clientCacheTtl = -1;
        }
        // ... the rules below, then the headers
        """, [1, 7, 9, 11, 13, 16, 18, 19, 20]);

    public static readonly GuideExcerpt Headers = new(PolicyFile, """
        if (clientCacheTtl == -1 && edgeCacheTtl == -1 && outputCacheTtl == -1)
            context.HttpContext.Response.GetTypedHeaders().CacheControl = new() { Private = true };

        if (clientCacheTtl != -1 || edgeCacheTtl != -1)
        {
            context.HttpContext.Response.GetTypedHeaders().CacheControl = new()
            {
                Public = edgeCacheTtl > 0,
                Private = edgeCacheTtl <= 0,
                MaxAge = clientCacheTtl == -1 ? null : TimeSpan.FromSeconds(clientCacheTtl),
                SharedMaxAge = edgeCacheTtl == -1 ? null : TimeSpan.FromSeconds(edgeCacheTtl)
            };
            context.HttpContext.Response.Headers.Append(HeaderNames.Vary, "Origin, X-Origin");

            if (edgeCacheTtl > 0)
                context.HttpContext.Response.Headers[CacheTagHeaderName] = $"{cacheTag},{AllResponsesCacheTag}";
            // ... OnStarting: no-store, private if the response turns out not cacheable, and this Cache-Control
            // again on one a shared cache keeps, over the no-store Blazor writes
        }

        if (outputCacheTtl > 0)
        {
            context.Tags.Add(cacheTag);
            context.Tags.Add(AllResponsesCacheTag);
            context.ResponseExpirationTimeSpan = TimeSpan.FromSeconds(outputCacheTtl);
        }
        """, [2, 8, 9, 10, 11, 13, 16, 23, 24]);

    public static readonly GuideExcerpt NotCacheable = new(PolicyFile, """
        private static bool IsResponseCacheable(HttpResponse response)
        {
            return response.StatusCode is StatusCodes.Status200OK
                && response.GetTypedHeaders().SetCookie.Any(sc => sc.Name != CookieRequestCultureProvider.DefaultCookieName) is false;
        }
        """, [3, 4]);

    public static readonly GuideExcerpt VaryRules = new(PolicyFile, """
        context.CacheVaryByRules.QueryKeys = "*";
        context.CacheVaryByRules.VaryByHost = true;
        context.CacheVaryByRules.HeaderNames = new[] { HeaderNames.Origin, "X-Origin" };

        // In Redis an entry outlives a deployment, and this version may render or answer the same url differently.
        context.CacheVaryByRules.VaryByValues.Add("AppVersion", appVersion);

        // Only a page's body is culture dependent - its text is translated and its direction flips.
        if (CultureInfoManager.InvariantGlobalization is false && context.HttpContext.IsBlazorPageContext())
        {
            context.CacheVaryByRules.VaryByValues.Add("Culture", FormattableString.Invariant($"{CultureInfo.CurrentCulture.Name}|{CultureInfo.CurrentUICulture.Name}"));
        }
        """, [1, 2, 3, 6, 9, 11]);

    public static readonly GuideExcerpt CultureRedirect = new(WebExtensionsFile, """
        // 302 and never cacheable: the target depends on the caller's cookie and Accept-Language, and a
        // remembered redirect would pin one user's language onto a url forever.
        context.Response.GetTypedHeaders().CacheControl = new() { NoStore = true, Private = true };
        context.Response.Redirect(UriHelper.BuildRelative(request.PathBase, $"/{culture}{barePath}", query));
        """, [3, 4]);

    public static readonly GuideExcerpt CacheTag = new(PolicyFile, """
        var cacheTag = (responseCacheAtt.CacheTagTemplate is not null ? CreateCacheTagFromTemplate(context.HttpContext, responseCacheAtt.CacheTagTemplate) : null)
                       ?? CreateCacheTag(new Uri(context.HttpContext.Request.GetUri().GetUrlWithoutCulture()).AbsolutePath);

        public static string CreateCacheTag(string relativePath)
        {
            var path = new Uri(CacheTagBaseUri, relativePath).AbsolutePath;

            return path.ToLowerInvariant().Replace(",", "%2c");
        }
        """, [2, 6, 8]);

    public static readonly GuideExcerpt Purge = new(ServiceFile, """
        public async Task PurgeCache(params string[] relativePaths)
        {
            await PurgeCacheTags([.. relativePaths.Select(AppResponseCachePolicy.CreateCacheTag)]);
        }

        public async Task PurgeCacheTags(params string[] cacheTags)
        {
            var tags = cacheTags.Distinct().ToArray();

            foreach (var tag in tags)
            {
                await outputCacheStore.EvictByTagAsync(tag, default);
            }
            // ... and the CDN, when one is wired up
        }

        public const string AttachmentCacheTagTemplate = "Attachment-{attachmentId}";
        """, [3, 12, 17]);

    public static readonly GuideExcerpt AttachmentGet = new(AttachmentControllerFile, """
        [AllowAnonymous]
        [HttpGet("{attachmentId}/{kind}")]
        [AppResponseCache(MaxAge = 3600 * 24 * 7, UserAgnostic = true, SkipOutputCache = true, CacheTagTemplate = ResponseCacheService.AttachmentCacheTagTemplate)]
        public async Task<IActionResult> GetAttachment(Guid attachmentId, AttachmentKind kind, CancellationToken cancellationToken = default)
        """, [3]);

    public static readonly GuideExcerpt AttachmentPurge = new(AttachmentControllerFile, """
        // After the loop: every kind shares one tag, and by now no blob is left for a racing read to re-cache.
        await responseCacheService.PurgeAttachmentCache(attachmentId);
        """, [2]);

    public static readonly GuideExcerpt ProfileImageUrl = new(UserDtoFile, """
        public string? GetProfileImageUrl(Uri absoluteServerAddress)
        {
            return HasProfileImage is false
                ? null
                : new Uri(absoluteServerAddress, $"/api/v1/Attachment/GetAttachment/{Id}/{AttachmentKind.UserProfileImageSmall}?v={Version}").ToString();
        }
        """, [5]);

    public static readonly GuideExcerpt Handler = new(HandlerFile, """
        var useCache = AppEnvironment.IsDevelopment() is false && AppPlatform.IsBlazorHybridOrBrowser;

        var cacheKey = useCache ? await BuildCacheKey(request) : string.Empty;

        if (useCache && memoryCache.TryGetValue(cacheKey, out ResponseMemoryCacheItems? cachedResponse))
        {
            memoryCacheStatus = "HIT";
            // ... rebuilds the HttpResponseMessage from the stored bytes and headers, synchronously
            return cachedHttpResponse;
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (useCache && response.IsSuccessStatusCode && response.Headers.CacheControl?.MaxAge is TimeSpan maxAge && maxAge > TimeSpan.Zero)
        {
            memoryCacheStatus = "MISS";
            var responseContent = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            memoryCache.Set(cacheKey, new ResponseMemoryCacheItems { Content = responseContent, StatusCode = response.StatusCode, ... }, options: new()
            {
                Size = responseContent.Length,
                AbsoluteExpirationRelativeToNow = maxAge
            });
        }
        """, [1, 5, 14, 20, 21]);

    public static readonly GuideExcerpt CacheKey = new(HandlerFile, """
        private async Task<string> BuildCacheKey(HttpRequestMessage request)
        {
            var user = IAuthTokenProvider.ParseAccessToken(await tokenProvider.GetAccessToken(), validateExpiry: false);

            var identity = "anonymous";
            // ... the user's id when signed in

            var culture = CultureInfoManager.InvariantGlobalization ? string.Empty : CultureInfo.CurrentUICulture.Name;

            return FormattableString.Invariant($"{identity}-{culture}-{request.Method}-{request.RequestUri}");
        }
        """, [5, 8, 10]);

    public static readonly GuideExcerpt PrerenderKey = new(PrerenderStateFile, """
        public static async Task<string> KeyForCaller(IAuthTokenProvider authTokenProvider, string key)
        {
            var user = IAuthTokenProvider.ParseAccessToken(await authTokenProvider.GetAccessToken(), validateExpiry: false);

            return user.IsAuthenticated() ? FormattableString.Invariant($"{user.GetUserId()} {key}") : key;
        }
        """, [5]);

    public static readonly GuideExcerpt MemoryCacheSettings = new(SharedAppSettingsFile, """
        "MemoryCache": {
            "SizeLimit": 268435456,
            "SizeLimit__Comment": "Total capacity of the L1 cache, in bytes (256 MB)."
        }
        """, [2]);

    /// <summary>What the servers' appsettings.json ship with: a store made with the Sales module behind Cloudflare keeps its pages at the edge.</summary>
    //#if (module == "Sales" && cloudflare == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const bool EdgeShipsOn = true;
    public const string ShippedFlags = "A store made with the Sales module ships with `EnableCdnEdgeCaching` `true` in the servers' appsettings.json, so Cloudflare keeps its pages and the products' api wherever it is deployed, and `false` in appsettings.Development.json, as no CDN sits in front of a local run; `EnableOutputCaching` ships `false`.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public const bool EdgeShipsOn = false;
    public const string ShippedFlags = "A new project ships with both flags `false` in the servers' appsettings.json, so until a deployment turns one on, only the client lifetime works, and not in Development.";
    //#endif

    public static readonly GuideExcerpt ResponseCachingSettings = new(ApiAppSettingsFile, $$"""
        "ResponseCaching": {
            "EnableOutputCaching": false,
            "EnableCdnEdgeCaching": {{(EdgeShipsOn ? "true" : "false")}}
        }
        """, [2, 3]);

    public static readonly GuideExcerpt FusionCache = new(ServerBuilderFile, """
        services
            .AddFusionCache()
            .AsHybridCache()
            .WithRegisteredMemoryCache()
            // ... with Redis: the backplane, the distributed cache and the distributed locker
            .WithDefaultEntryOptions(options => options.Size = AppMemoryCache.EstimatedEntrySizeInBytes)
            .WithOptions(options => options.DefaultEntryOptions.EnableAutoClone = builder.Environment.IsDevelopment())
            .WithCacheKeyPrefix("Boilerplate:Cache:");

        services.AddFusionOutputCache(); // For ASP.NET Core Output Caching with FusionCache
        """, [2, 6, 7, 10]);

    public static readonly string[][] MemoryCharges =
    [
        ["An output cache response body", "its exact length", "`FusionOutputCacheStore` (`AddFusionOutputCache`)"],
        ["A response the client keeps in memory", "its exact length", "`CacheDelegatingHandler`"],
        ["Anything else: FusionCache data entries, 3rd party libraries", "`AppMemoryCache.EstimatedEntrySizeInBytes`, 4 KB", "`WithDefaultEntryOptions` and `AppMemoryCache.CreateEntry`"]
    ];

    public static readonly GuideExcerpt AntiforgeryTrade = new(AntiforgeryFile, """
        public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext)
        {
            if (httpContext.IsSharedResponseCacheEnabled())
                return originalAntiforgeryImplementation.GetTokens(httpContext); // No cookie, and no no-store/Pragma headers either.

            // ... removes the policy's Cache-Control first
            return originalAntiforgeryImplementation.GetAndStoreTokens(httpContext);
        }
        """, [3, 4, 7]);


    public const string TagPath = "/terms";

    public static readonly CacheTagVariant[] TagVariants =
    [
        new("/en-US/terms", "English: the culture is in the path"),
        new("/fa-IR/terms", "Persian: another path, and the output cache varies by culture too"),
        new("/en-US/terms?utm_source=newsletter", "QueryKeys = \"*\": every query string is an entry of its own"),
        new("/fa-IR/terms?utm_source=newsletter", "Persian and a query string: still the same tag")
    ];

    public static readonly string HeadersSample = $"""
        Cache-Control: public, max-age=300, s-maxage=3600
        Vary: Origin, X-Origin
        Cache-Tag: {TagPath}
        App-Cache-Response: Output:3600,Edge:3600,Client:300
        """;

    //#if (module == "Admin" || module == "Sales")
    public const string ProductImageDtoFile = "src/Shared/Features/Products/ProductImageDto.cs";

    public const string ProductCacheFile = "src/Server/Boilerplate.Server.Api/Features/Products/ProductCache.cs";

    public const string CachePurgeJobFile = "src/Server/Boilerplate.Server.Api/Features/Products/CachePurgeJobRunner.cs";

    public static readonly GuideExcerpt ProductTags = new(ProductCacheFile, """
        // On ProductPage and ProductViewController: CacheTagTemplate = ProductDto.CacheTagTemplate, "Product-{id}",
        // and SharedCacheTag = ProductDto.OtherProductsCacheTag where it shows other products

        private static readonly string[] catalogPaths = ["/api/v1/ProductView/Get", "/api/v1/ProductView/GetCategories", "/products.xml", "/"];

        public static async Task PurgeProductCacheOnceSaved(this AppDbContext dbContext, int[] shortIds, CancellationToken cancellationToken, bool isRating = false)
        {
            await dbContext.PendingCachePurges.AddRangeAsync(CreateTags(shortIds, isRating).Select(tag => new PendingCachePurge { Tag = tag }), cancellationToken);
        }
        """, [1, 4, 8]);

    public static readonly GuideExcerpt PurgeBatch = new(CachePurgeJobFile, """
        [AutomaticRetry(Attempts = 0) /*The next run takes over the rows a refused request leaves.*/]
        public async Task PurgePending(CancellationToken cancellationToken)
        {
            // ... take the rows saved so far, and read their distinct tags

            foreach (var chunk in tags.Chunk(ResponseCacheService.MaxTagsPerRequest))
            {
                await responseCacheService.PurgeCacheTagsAndWait(chunk, cancellationToken);

                // ... delete this chunk's rows
            }
        }
        """, [6, 8, 10]);

    public static readonly GuideExcerpt ProductImageUrl = new(ProductImageDtoFile, """
        private string GetUrl(Uri absoluteServerAddress, AttachmentKind kind) => new Uri(absoluteServerAddress, $"/api/v1/Attachment/GetAttachment/{Id}/{kind}").ToString();
        """, [1]);
    //#endif

    //#if (module == "Admin")
    public const string ProductControllerFile = "src/Server/Boilerplate.Server.Api/Features/Products/ProductController.cs";

    public static readonly GuideExcerpt ProductUpdate = new(ProductControllerFile, """
        [HttpPut]
        public async Task<ProductDto> Update(ProductDto dto, CancellationToken cancellationToken)
        {
            // ... load, patch, validate
            await DbContext.PurgeProductCacheOnceSaved([entityToUpdate.ShortId], cancellationToken);

            await DbContext.SaveChangesAsync(cancellationToken);

            return await Get(entityToUpdate.Id, cancellationToken);
        }

        [HttpPost("{id}")]
        public async Task InvalidateCache(Guid id, CancellationToken cancellationToken)
        {
            // ... read its short id
            await responseCacheService.PurgeCacheTags(ProductCache.CreateTags([shortId]));
        }
        """, [5, 7, 16]);
    //#endif

    //#if (multitenant == true)
    public const string AuthDelegatingHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/AuthDelegatingHandler.cs";

    public const string TenantInUrlMiddlewareFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/TenantInUrlMiddleware.cs";

    public static readonly GuideExcerpt TenantRules = new(PolicyFile, """
        var currentTenantId = context.HttpContext.User.GetTenantId();
        if (currentTenantId is not null)
        {
            context.CacheVaryByRules.VaryByValues.Add("Tenant", currentTenantId.Value.ToString());
        }

        // ...

        if (currentTenantId is not null
            && context.HttpContext.Request.Query.ContainsKey(AppResponseCacheAttribute.TenantQueryParameterName) is false
            && responseCacheAtt.TenantAgnostic is false)
        {
            // ... the edge would hand every visitor of store-a.com someone's own products as store A's catalogue.
            clientCacheTtl = -1;
            edgeCacheTtl = -1;
        }
        """, [4, 10, 11, 14, 15]);

    public static readonly GuideExcerpt PurgeTenant = new(ServiceFile, """
        public async Task PurgeTenantResponses(Guid tenantId, string?[] names, string?[] domains)
        {
            if (tenantId == TenantConfiguration.FallbackTenantId)
            {
                // Its visitors come by any host that is no other tenant's (See TenantProvider).
                await PurgeAllResponses();
                return;
            }

            // The profile goes first, so a page rendered meanwhile can't show the old one.
            await PurgeCacheTags([
                AppResponseCachePolicy.CreateCacheTag("/api/v1/Tenant/GetProfile"),
                AppResponseCachePolicy.CreateTenantCacheTag(tenantId),
                .. names.OfType<string>().Select(AppResponseCachePolicy.CreateSubDomainCacheTag),
                .. domains.OfType<string>().Select(AppResponseCachePolicy.CreateHostCacheTag)
            ]);
        }
        """, [6, 13, 14, 15]);

    public static readonly GuideExcerpt TenantInUrl = new(AuthDelegatingHandlerFile, """
            if (isInternalRequest)
            {
                SetTenantInUrl(request);
            }

            return await base.SendAsync(request, cancellationToken);
        }
        catch (KnownException _) when (_ is ForbiddenException or UnauthorizedException)
        {
            // ... refresh the access token
            var accessToken = await authManager.RefreshToken(requestedBy: nameof(AuthDelegatingHandler));

            request.Headers.Authorization = accessToken is null ? null : new AuthenticationHeaderValue("Bearer", accessToken);
            SetTenantInUrl(request); // The refreshed token may name another tenant, or none when the refresh failed.

            return await base.SendAsync(request, cancellationToken);
        }
        """, [3, 13, 14]);

    public static readonly GuideExcerpt TenantInUrlCheck = new(TenantInUrlMiddlewareFile, """
        public class TenantInUrlMiddleware(RequestDelegate next)
        {
            public async Task InvokeAsync(HttpContext context)
            {
                if (context.Request.Query.TryGetValue(AppResponseCacheAttribute.TenantQueryParameterName, out var tenantInUrl)
                    && (Guid.TryParse(tenantInUrl, out var tenantId) is false || context.User.GetTenantId() != tenantId))
                {
                    throw new UnauthorizedException().WithData("Reason", "The tenant in the url is not the one of the access token.");
                }

                await next(context);
            }
        }
        """, [5, 6, 8]);
    //#endif

    //#if (cloudflare == true)
    public const string ServerApiSettingsFile = "src/Server/Boilerplate.Server.Api/ServerApiSettings.cs";
    public const string CloudflareHealthCheckFile = "src/Server/Boilerplate.Server.Api/Infrastructure/HealthChecks/CloudflareHealthCheck.cs";

    public static readonly GuideExcerpt CloudflareEnqueue = new(ServiceFile, """
        if (serverApiSettings.Cloudflare?.Configured is true)
        {
            // A failed purge must not fail a change that is already saved; the job retries it instead.
            backgroundJobClient.Enqueue<ResponseCacheService>(x => x.PurgeCloudflareCache(tags));
        }

        [AutomaticRetry(Attempts = 34, DelaysInSeconds = [15, 60, 180, 600, 1800, 21600])]
        public async Task PurgeCloudflareCache(string[] tags, PerformContext context = null!, CancellationToken cancellationToken = default)

        public virtual async Task PurgeCloudflareTags(string[] tags, CancellationToken cancellationToken)
        {
            foreach (var zoneId in serverApiSettings.Cloudflare.ZoneIds)
            {
                // Cloudflare accepts at most 100 tags per purge call.
                foreach (var tagsChunk in tags.Chunk(100))
                {
                    // POST {zoneId}/purge_cache with { tags }, then check the body's success flag, not only the status
                }
            }
        }
        """, [4, 7, 12, 15]);

    public static readonly GuideExcerpt CloudflareSettings = new(ApiAppSettingsFile, """
        "Cloudflare": {
            "ApiToken": null,
            "ZoneIds": [],
            "ZoneIds_Comment": "The ResponseCacheService purges the edge cache by cache-tag, which covers every hostname of a zone at once. Add more than one zone id only if your app is served from domains belonging to different Cloudflare zones."
        }
        """, [2, 3]);
    //#endif

    //#if (redis == true)
    public const string AppHostExtensionsFile = "src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs";

    public static readonly GuideExcerpt RedisConnections = new(ApiAppSettingsFile, """
        "redis-cache": null,
        "redis-cache_Comment": "Redis for FusionCache L2 distributed cache layer and SignalR backplane - no persistence needed, acts as fast ephemeral cache",
        "redis-persistent": null,
        "redis-persistent_Comment": "Redis for Hangfire background jobs and distributed locking - requires persistence for durability",
        """, [1, 3]);
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(AttributeFile),
        new(PolicyFile),
        new(ServiceFile),
        new(HandlerFile),
        new(HttpContextExtensionsFile),
        new(AntiforgeryFile),
        new(AppRazorFile),
        new(WebExtensionsFile),
        new(WebMiddlewaresFile),
        new(ApiMiddlewaresFile),
        new(HomePageFile),
        new(TermsPageFile),
        new(StatisticsControllerFile),
        new(AttachmentControllerFile),
        new(UserDtoFile),
        //#if (module == "Admin" || module == "Sales")
        new(ProductImageDtoFile),
        //#endif
        //#if (module == "Admin")
        new(ProductControllerFile),
        //#endif
        //#if (multitenant == true)
        new(AuthDelegatingHandlerFile),
        new(TenantInUrlMiddlewareFile),
        //#endif
        new(PrerenderStateFile),
        new(AppMemoryCacheFile),
        new(ServerBuilderFile),
        new(ServerSharedSettingsFile),
        new(SharedAppSettingsFile),
        new(ApiAppSettingsFile),
        //#if (cloudflare == true)
        new(ServerApiSettingsFile),
        new(CloudflareHealthCheckFile),
        new("Cloudflare: purge by cache-tag", "https://developers.cloudflare.com/cache/how-to/purge-cache/purge-by-tags/"),
        //#endif
        //#if (redis == true)
        //#if (aspire == true)
        new(AppHostExtensionsFile),
        //#endif
        //#endif
        new("FusionCache", "https://github.com/ZiggyCreatures/FusionCache")
    ];
}
