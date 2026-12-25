namespace Boilerplate.Workbench.Components.Pages.Boards.SemanticSearch;

/// <summary>A visual among the semantic search guide's text (<see cref="SemanticSearchVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class SemanticSearchVisualView
{
    [AutoInject] private SemanticSearchBoardStore store = default!;

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private static readonly double threshold = double.Parse(SemanticSearchFacts.DistanceThreshold, CultureInfo.InvariantCulture);

    private int Query => Math.Clamp(store.Query, 0, SemanticSearchFacts.Queries.Length - 1);

    // Closest first, as SearchProducts orders them.
    private IEnumerable<SemanticSearchProduct> Ranked => SemanticSearchFacts.Products.OrderBy(product => product.Distances[Query]);

    private int VectorMatches => SemanticSearchFacts.Products.Count(product => product.Distances[Query] < threshold);

    private int NameMatches => SemanticSearchFacts.Products.Count(product => product.NameMatches[Query]);

    private static bool Within(double distance) => distance < threshold;

    // The bar's length, out of a distance of 1.
    private static string Width(double distance) => string.Create(CultureInfo.InvariantCulture, $"{Math.Min(distance, 1) * 100:0.#}%");

    private static string ThresholdAt => Width(threshold);

    protected override void OnInitialized()
    {
        Subscribe(store);
        base.OnInitialized();
    }
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class SemanticSearchVisuals
{
    /// <summary>A search to pick, and how far each seeded product is from it, beside what a name match finds.</summary>
    public const string Distances = "distances";

    /// <summary>The texts Embed sends for a product, their weights, and the one vector they become.</summary>
    public const string Recipe = "recipe";

    /// <summary>The two steps of a reranking query on a DiskANN index.</summary>
    public const string Rerank = "rerank";
}
