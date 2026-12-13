namespace Boilerplate.Workbench.Components.Pages.Boards.ResponseCaching;

/// <summary>A visual among the Response Caching guide's text (<see cref="ResponseCachingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ResponseCachingVisualView
{
    [AutoInject] private ResponseCachingBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private bool signedIn => store.SignedIn;
    private bool development => store.Development;
    private bool outputCaching => store.OutputCachingOff is false;
    private bool edgeCaching => store.EdgeCachingOff is false;

    /// <summary>The four layers' short names, in the order of ResponseCachingFacts.Layers.</summary>
    private static readonly string[] CaseLayerNames = ["Memory", "Browser", "Edge", "Output"];

    private CacheEndpoint Endpoint => ResponseCachingFacts.Endpoints.FirstOrDefault(endpoint => endpoint.Key == store.Endpoint) ?? ResponseCachingFacts.Endpoints[0];

    protected override void OnInitialized()
    {
        Subscribe(store);
    }

    /// <summary>What AppResponseCachePolicy.CacheRequestAsync gives each layer for the endpoint and request picked, and the first rule that turned a layer off.</summary>
    private CacheOutcome Outcome
    {
        get
        {
            var endpoint = Endpoint;
            var sharedMaxAge = endpoint.SharedMaxAge == -1 ? endpoint.MaxAge : endpoint.SharedMaxAge;

            var client = new CacheLifetime(endpoint.MaxAge, endpoint.MaxAge == -1 ? "MaxAge isn't set" : null);
            var edge = new CacheLifetime(sharedMaxAge, null);
            var output = new CacheLifetime(sharedMaxAge, null);

            edge = edge.TurnOffWhen(edgeCaching is false, "EnableCdnEdgeCaching is false");
            output = output.TurnOffWhen(outputCaching is false, "EnableOutputCaching is false");
            output = output.TurnOffWhen(endpoint.SkipOutputCache, "SkipOutputCache");
            client = client.TurnOffWhen(development, "Development");

            var userSpecific = signedIn && endpoint.UserAgnostic is false;
            client = client.TurnOffWhen(userSpecific, "signed in, not UserAgnostic");
            edge = edge.TurnOffWhen(userSpecific, "signed in, not UserAgnostic");
            output = output.TurnOffWhen(userSpecific, "signed in, not UserAgnostic");

            var tenantNotInUrl = signedIn && ResponseCachingFacts.SignedInCarriesTenant && endpoint.AskedWithTenant is false && endpoint.TenantAgnostic is false;
            client = client.TurnOffWhen(tenantNotInUrl, "signed in, no _tenant in the url");
            edge = edge.TurnOffWhen(tenantNotInUrl, "signed in, no _tenant in the url");

            string cacheControl;
            if (client.IsOn is false && edge.IsOn is false)
            {
                // Nothing for the browser or the CDN: private when no layer is left at all, nothing written when only the output cache keeps it.
                cacheControl = output.IsOn ? "none" : "private";
            }
            else
            {
                List<string> directives = [edge.IsOn ? "public" : "private"];
                if (client.IsOn) directives.Add($"max-age={client.Ttl}");
                if (edge.IsOn) directives.Add($"s-maxage={edge.Ttl}");
                cacheControl = string.Join(", ", directives);
            }

            // On a page with no shared layer on, ASP.NET Core's antiforgery writes its own (SharedResponseCacheCompatibleAntiforgery).
            var antiforgery = endpoint.IsPage && output.IsOn is false && edge.IsOn is false;
            if (antiforgery)
            {
                cacheControl = "no-cache, no-store";
            }

            return new(client, edge, output, cacheControl, antiforgery, $"Output:{output.Ttl},Edge:{edge.Ttl},Client:{client.Ttl}");
        }
    }

    private static string Duration(int seconds) => seconds switch
    {
        >= 86400 when seconds % 86400 == 0 => seconds / 86400 is 1 ? "1 day" : $"{seconds / 86400} days",
        >= 3600 when seconds % 3600 == 0 => seconds / 3600 is 1 ? "1 hour" : $"{seconds / 3600} hours",
        >= 60 when seconds % 60 == 0 => $"{seconds / 60} min",
        _ => $"{seconds} s"
    };
}

/// <summary>A layer's lifetime in seconds, -1 when off, and the rule that turned it off.</summary>
public sealed record CacheLifetime(int Ttl, string? OffBecause)
{
    public bool IsOn => Ttl != -1;

    /// <summary>Off when <paramref name="condition"/> holds; a layer already off keeps the reason it was turned off for first.</summary>
    public CacheLifetime TurnOffWhen(bool condition, string because) => condition && IsOn ? new(-1, because) : this;
}

/// <summary>What the policy does with a request: each layer's lifetime and the headers the response leaves with.</summary>
public sealed record CacheOutcome(CacheLifetime Client, CacheLifetime Edge, CacheLifetime Output, string CacheControl, bool Antiforgery, string AppCacheResponse);

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ResponseCachingVisuals
{
    /// <summary>A request on its way down through the four layers, and what each one is.</summary>
    public const string Flow = "flow";

    /// <summary>The project's cached endpoints, and what the policy gives each layer for the request picked.</summary>
    public const string Calculator = "calculator";

    /// <summary>The urls one page is cached under, and the one tag they share.</summary>
    public const string Tags = "tags";

    /// <summary>The cases the policy tells apart, each with what the four layers do to a pre-rendered page and to a JSON api answer.</summary>
    public const string Cases = "cases";
}
