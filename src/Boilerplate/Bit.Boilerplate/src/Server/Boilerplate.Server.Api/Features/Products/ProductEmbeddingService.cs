//+:cnd:noEmit
using System.Text.RegularExpressions;
//#if (database == "PostgreSQL")
using Pgvector.EntityFrameworkCore;
//#endif

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>
/// Approaches to implement text search:
/// 1- Simple string matching (e.g., `Contains` method).
/// 2- Full-text search using database capabilities (e.g., PostgreSQL's full-text search).
/// 3- Vector-based search using embeddings (e.g., using OpenAI's embeddings).
/// 4- Hybrid approach combining full-text search and vector-based search.
/// The vector-based search is overkill for products search, but we implemented it here so you can see how to implement it in case you need it for other scenarios.
/// </summary>
public partial class ProductEmbeddingService
{
    // Each model spreads its distances differently: these suit the two models the settings name.
    private const float DISTANCE_THRESHOLD = 0.45f;
    private const float AVERAGE_MARGIN = 0.03f;

    [AutoInject] private IHostEnvironment env = default!;
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator = default!;

    /// <param name="clearlyCloserOnly">
    /// For a list that somebody reads to its end: only the products clearly closer than the average one, as anything typed is a bit close to every product.
    /// The assistant narrows the products by price afterwards and picks among them, so it takes more.
    /// </param>
    public async Task<IQueryable<Product>> SearchProducts(string searchQuery, CancellationToken cancellationToken, bool clearlyCloserOnly = false)
    {
        if (AppDbContext.IsEmbeddingEnabled is false && env.IsDevelopment())
        {
            // The assistant searches with a whole sentence. A long word says more than a short one, such as "for".
            string[] words = [.. Regex.Matches(searchQuery.ToSearchText(), @"\w+").Select(word => word.Value).Distinct()];

            return dbContext.Products
                .Where(p => words.Any(word => (p.SearchText + " " + p.Category!.SearchText).Contains(word)))
                .OrderByDescending(p => words.Where(word => (p.SearchText + " " + p.Category!.SearchText).Contains(word)).Sum(word => word.Length)).ThenBy(p => p.ShortId);
        }

        if (AppDbContext.IsEmbeddingEnabled is false)
            throw new InvalidOperationException($"Searching products needs {nameof(AppDbContext)}.{nameof(AppDbContext.IsEmbeddingEnabled)} set to true, and a migration for the column it adds. (See specs/search.md)");

        // It would be a good idea to try finding products using full-text search first, and if not enough results are found, then use the vector-based search.
        // Note that test products data that have been seeded do not have embeddings, so only their names and numbers find them.

        var text = searchQuery.ToSearchText();
        if (int.TryParse(text, out var shortId)) // A number has no meaning to be close to.
            return dbContext.Products.Where(p => p.ShortId == shortId || p.SearchText.Contains(text)).OrderByDescending(p => p.ShortId == shortId).ThenBy(p => p.Name);

        var embeddedSearchQuery = await embeddingGenerator.GenerateAsync(searchQuery, cancellationToken: cancellationToken);

        //#if (database == "PostgreSQL")
        var value = new Pgvector.Vector(embeddedSearchQuery.Vector);
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        var value = new Microsoft.Data.SqlTypes.SqlVector<float>(embeddedSearchQuery.Vector);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        return dbContext.Products
        //#if (database == "PostgreSQL")
            .Where(p => p.SearchText.Contains(text)
                || (p.Embedding!.CosineDistance(value) < DISTANCE_THRESHOLD
                    && (clearlyCloserOnly == false || p.Embedding!.CosineDistance(value) < dbContext.Products.Average(other => other.Embedding!.CosineDistance(value)) - AVERAGE_MARGIN)))
            .OrderByDescending(p => p.SearchText.Contains(text)) // Half a word has no meaning to be close to.
            .ThenBy(p => p.Embedding!.CosineDistance(value));
        //#elif (database == "SqlServer")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
            .Where(p => p.SearchText.Contains(text)
                || (p.Embedding.HasValue && EF.Functions.VectorDistance("cosine", p.Embedding.Value, value) < DISTANCE_THRESHOLD
                    && (clearlyCloserOnly == false || EF.Functions.VectorDistance("cosine", p.Embedding.Value, value) < dbContext.Products.Where(other => other.Embedding.HasValue).Average(other => EF.Functions.VectorDistance("cosine", other.Embedding!.Value, value)) - AVERAGE_MARGIN)))
            .OrderByDescending(p => p.SearchText.Contains(text)) // Half a word has no meaning to be close to.
            .ThenBy(p => EF.Functions.VectorDistance("cosine", p.Embedding!.Value, value));
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    }

    public async Task Embed(Product product, CancellationToken cancellationToken)
    {
        // Not `&& env.IsDevelopment()` like SearchProducts above. With embeddings off, ProductConfiguration calls
        // `builder.Ignore(p => p.Embedding)`, so there is no column to write to: generating a vector anyway would bill
        // the embedding API per product write and then discard the result without a word. Reading is meant to fail
        // loudly on that misconfiguration; writing has nothing to be loud about.
        if (AppDbContext.IsEmbeddingEnabled is false)
            return;

        List<(string text, float weight)> inputs = [];

        await dbContext.Entry(product)
            .Reference(p => p.Category)
            .LoadAsync(cancellationToken);

        inputs.Add(($"Id: {product.ShortId}", 0.9f));
        inputs.Add(($"Name: {product.Name}", 0.9f));
        if (string.IsNullOrWhiteSpace(product.Summary) is false)
        {
            inputs.Add((product.Summary, 0.8f));
        }
        if (string.IsNullOrWhiteSpace(product.DescriptionText) is false)
        {
            inputs.Add((product.DescriptionText, 0.7f));
        }
        inputs.AddRange(product.Highlights.Select(highlight => (highlight, 0.6f)));
        inputs.AddRange(product.Specifications.Select(specification => (specification.ToString(), 0.5f)));
        inputs.AddRange(product.Images.Where(image => string.IsNullOrWhiteSpace(image.AltText) is false).Select(image => (image.AltText!, 0.5f)));
        inputs.Add((product.Category!.Name!, 0.9f));

        var texts = inputs.Select(i => i.text).ToArray();

        var embeddingsResponse = await embeddingGenerator.GenerateAsync(texts, cancellationToken: cancellationToken);

        var vectors = embeddingsResponse.Select(e => e.Vector.ToArray()).ToArray();
        var weights = inputs.Select(t => t.weight).ToArray();

        if (vectors.Any(v => v.Length != vectors[0].Length))
        {
            throw new InvalidOperationException("All embedding vectors must have the same length.");
        }

        var embedding = new float[vectors[0].Length];
        for (int i = 0; i < embedding.Length; i++)
        {
            embedding[i] = 0f;
            for (int j = 0; j < vectors.Length; j++)
            {
                embedding[i] += weights[j] * vectors[j][i];
            }
        }

        // L2 normalize the embedding for cosine distance stability
        float norm = (float)Math.Sqrt(embedding.Sum(v => v * v));
        if (norm > 0)
        {
            for (int i = 0; i < embedding.Length; i++)
            {
                embedding[i] /= norm;
            }
        }

        product.Embedding = new(embedding);
    }
}
