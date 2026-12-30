//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.SemanticSearch;

/// <summary>
/// How the project searches products by meaning, stop by stop, read from the code each stop points at, in the template's
/// conditions of what each part describes.
/// </summary>
public static class SemanticSearchTourFacts
{
    public static readonly GuideStop Approaches = new("approaches", "Four ways", BitIconName.Search, "Four ways to search text",
        "From a plain Contains to search by meaning: the project ships the third, vector search.",
        [
            new GuideText("Text can be searched four ways, each smarter and costlier than the last. The project implements vector search on products, and its own code says why: it's overkill for a product list, but it's there so you see how it's done for when you need it."),
            new GuideTable(["Approach", "How", "Gains", "Costs"],
            [
                ["Simple string matching", "`products.Where(p => p.Name.Contains(\"laptop\"))`", "simple, nothing to set up", "exact or partial keywords only: no meaning, no synonyms"],
                ["Full-text search", "the database's own, like PostgreSQL's full-text search or SQL Server's Full-Text Search", "faster than matching, with stemming and ranking", "still keywords: no meaning, no other languages"],
                ["Vector search, this project's", "an embedding model turns text into vectors, through Microsoft.Extensions.AI's `IEmbeddingGenerator<string, Embedding<float>>`", "finds by meaning, in other words, across languages", "an AI model to run or pay for, more setup, more compute"],
                ["Hybrid", "full-text search first, vector search when it finds too few", "the speed of one, the understanding of the other", "the most complex to build"]
            ]),
            new GuideCode(SemanticSearchFacts.ServiceSummary),
            new GuideText("Vector search is overkill for simple catalogs with plain names, for exact-match searches, and where speed matters more than understanding on simple data. It pays off for:"),
            new GuideList(
                "large bodies of text: articles, documents, knowledge bases;",
                "content in several languages;",
                "queries that use synonyms and related ideas;",
                "recommendations, routing support tickets, FAQs and chatbots.")
        ],
        new("partno", "Your users look parts up by their exact part number. Which search fits?",
        [
            new("keyword", "A string match or full-text search", true, "Exact matches are what keyword search does best, and cheaply."),
            new("vector", "Vector search: it's the most capable", false, "It finds by meaning, and a part number has none; each search also costs a call to a model."),
            new("hybrid", "Hybrid, to be safe", false, "It adds the most complexity for nothing an exact match needs.")
        ]));

    public static readonly GuideStop Embeddings = new("embeddings", "Embeddings", BitIconName.Globe, "Embeddings: meaning as numbers",
        "A model turns a text into a vector; texts that mean the same land close together.",
        [
            new GuideText("An embedding is a list of numbers, a vector, that a model gives a text: think of it as coordinates in a space of many dimensions. Texts with much the same meaning get vectors that point the same way, whatever their words:"),
            new GuideCode(SemanticSearchFacts.EmbeddingSample),
            new GuideText($"Cosine distance measures the angle between two vectors: 0 is the same direction, the same meaning, and it grows as they part. `SearchProducts` keeps the products closer than `{SemanticSearchFacts.DistanceThreshold}` to the search's vector, closest first. Try three searches on a few of the seeded products:"),
            new GuideVisual(SemanticSearchVisuals.Distances),
            new GuideText("A keyword search for \"laptop computer\" finds only products with those words. A vector search also finds \"notebook\", \"PC\" and \"portable workstation\", and products described in other related terms. And as a vector stands for the meaning, not the words, an English search can find text in other languages: \"Portable notebook PC\", but also \"Ordinateur portable\", \"Computadora portátil\" and \"Tragbarer Computer\"."),
            new GuideCallout(true, "Across languages takes a multilingual model", "Both models the settings name map many languages into one space: `google/gemini-embedding-2`, and `Alibaba-NLP/gte-multilingual-base`, which the project runs locally. A model that learned English only, such as `BAAI/bge-small-en-v1.5`, is smaller, and finds little for a search in another language.")
        ],
        new("french", "A user searches in French, and your products are described in English. When can vector search find them?",
        [
            new("multilingual", "With a multilingual model, such as gte-multilingual-base", true, "Its vector for the French query lands near the English text that means the same."),
            new("any", "With any model: vectors have no language", false, "Only as far as the model learned the language; bge-small-en-v1.5 learned English."),
            new("translate", "Always: SearchProducts translates the query first", false, "Nothing in it translates. The model does that work, or doesn't.")
        ]));

    public static readonly GuideStop Generator = new("generator", "The generator", BitIconName.Plug, "The embedding generator: where vectors come from",
        "No model runs inside the app: one generator is registered from the AI settings, or none.",
        [
            new GuideText("`ProductEmbeddingService` asks for an `IEmbeddingGenerator<string, Embedding<float>>` and never names a provider. There is no local, in-process model: `Program.Services.cs` registers one generator from the `AI` section of `appsettings.json` in `Boilerplate.Server.Api`, the first that is configured:"),
            new GuideCode(SemanticSearchFacts.Registration),
            new GuideTable(["Set", "Generator"],
            [
                ["`AI:OpenAI:EmbeddingApiKey`", "an OpenAI-compatible one, at `AI:OpenAI:EmbeddingEndpoint` with `AI:OpenAI:EmbeddingModel`"],
                ["otherwise `AI:HuggingFace:EmbeddingEndpoint`", "a Hugging Face Text Embeddings Inference endpoint, with `AI:HuggingFace:EmbeddingApiKey` when it needs one"],
                ["neither", "none: whatever injects one, starting with `ProductEmbeddingService`, fails to activate, even with embeddings off. Keep one configured."]
            ]),
            .. SemanticSearchFacts.LocalEndpoint,
            new GuideCode(SemanticSearchFacts.HuggingFaceSettings),
            new GuideText("A published server must name a real one: `http://localhost:7400` answers nothing there. For production, use a more accurate model: an Open Router key in `AI:OpenAI:EmbeddingApiKey` is all the shipped `google/gemini-embedding-2` needs. Any other OpenAI-compatible provider works too, with its endpoint and model beside its key. Or point `AI:HuggingFace:EmbeddingEndpoint` at a hosted model, such as `https://api-inference.huggingface.co/models/...`, with its `EmbeddingApiKey`."),
            new GuideCode(SemanticSearchFacts.OpenAiSettings),
            new GuideCallout(false, "Is it answering?", "The `aiEmbedding` health check embeds the word \"ping\" with the app's own generator, whichever it is, and reports its vector's `Dimensions`, the number the next stop needs. It runs with the app's other health checks (the Logging, OpenTelemetry and health checks board, `/boards/logging-telemetry-health`). The dev MCP server's (`/dev-mcp`) `GetDeploymentInfo` tool shows which embedding settings are set, and whether `IsEmbeddingEnabled` is on.")
        ],
        new("both", "You set AI:OpenAI:EmbeddingApiKey and leave AI:HuggingFace:EmbeddingEndpoint as shipped. Which generator does the server use?",
        [
            new("openai", "The OpenAI-compatible one", true, "The key is checked first; the Hugging Face endpoint is only the fallback."),
            new("huggingface", "Hugging Face, as its endpoint is set", false, "An endpoint counts only when `AI:OpenAI:EmbeddingApiKey` is empty."),
            new("both", "Both, taking turns", false, "Exactly one generator is registered.")
        ]));

    public static readonly GuideStop Dimensions = new("dimensions", "Dimensions", BitIconName.Database, "The column must fit the model",
        "Each model returns vectors of one size, and the Embedding column holds exactly that size.",
        [
            new GuideText($"`Product.Embedding` is the vector of each product, a nullable vector type on {SemanticSearchFacts.DatabaseName}:"),
            new GuideCode(SemanticSearchFacts.EmbeddingProperty),
            new GuideText("Its column is `vector(768)`, set in `ProductConfiguration`. It fits both models the settings name: the local Hugging Face model you get out of the box returns 768 numbers, and `Program.Services.cs` asks the hosted one for as many (`defaultModelDimensions`):"),
            new GuideCode(SemanticSearchFacts.ColumnConfiguration),
            new GuideTable(["Model", "Vector size", "Where it comes from"],
            [
                ["`Alibaba-NLP/gte-multilingual-base`", "768", "the Hugging Face model the project runs locally"],
                ["`google/gemini-embedding-2`", "768, as asked; 3072 unless asked", "the shipped `AI:OpenAI:EmbeddingModel`"]
            ]),
            new GuideCallout(true, "Pick the model before the migration", "For a model of another size, change `vector(768)` and `defaultModelDimensions` before you add the migration that creates the column. Changing models later changes the meaning of every stored vector, even at the same size: every product is embedded again, and `DISTANCE_THRESHOLD` is chosen again.")
        ],
        new("mismatch", "You switch to a model that returns 1024 numbers and leave vector(768). What happens when a product is embedded and saved?",
        [
            new("fails", "The save fails: 1024 numbers don't fit a 768 column", true, "The size is part of the column's type, so the database refuses the vector."),
            new("trim", "The vector is cut to 768 numbers", false, "Nothing trims it, and a cut vector wouldn't mean the same."),
            new("accuracy", "It saves, and search is a little less accurate", false, "It never gets saved: the database checks the size.")
        ]));

    public static readonly GuideStop Enable = new("enable", "Turn it on", BitIconName.PowerButton, "Turn it on: IsEmbeddingEnabled",
        "Embeddings are off in a new project; one flag on AppDbContext turns them on.",
        [
            new GuideCode(SemanticSearchFacts.Flag),
            new GuideList(
                "`true`: `Product.Embedding` is a vector column (the previous stop).",
                "`false`: the model ignores the property, so the database has no such column.",
                "It's a constant of the code, not a setting: the same in every environment a build runs in."),
            .. SemanticSearchFacts.FlagParts,
            new GuideText("Flipping it changes the model, so add a migration next: `bit migration add <MigrationName>`. In Development the app applies it when it starts; a deployment applies it with `MigrateDatabaseAndExit` before the new version starts. The Entity Framework Core board (`/boards/efcore`) has the rest of migrations."),
            new GuideText("Mind what the flag does when it's `false`. `SearchProducts` falls back to a plain name match only in Development:"),
            new GuideTable(["`IsEmbeddingEnabled`", "Environment", "SearchProducts", "Embed"],
            [
                ["`false`, as shipped", "Development", "a match of names and categories, by words", "returns at once: no call, no vector"],
                ["`false`", "Staging or Production", "fails at once, and the log names the setting", "returns at once: no call, no vector"],
                ["`true`", "any", "the query's vector against every product's", "asks the generator and sets the vector"]
            ]),
            new GuideText("That's deliberate. A Staging or Production server with the flag off, or with no generator configured, is a misconfiguration, and it's meant to fail loudly rather than quietly serve worse results that nobody notices. So outside Development, treat \"embeddings on\" and \"a generator configured\" as requirements, not options."),
            new GuideText("`Embed` checks the flag alone, in every environment: with no column to write to, a vector would bill the provider for every product saved and then be thrown away."),
            new GuideCallout(true, "The database must search vectors", $"{SemanticSearchFacts.DatabaseServer} Sqlite and MySql have no vector type here, which is why projects on them have no semantic search.")
        ],
        new("prod", "Embeddings are still off and you deploy to Production. A user searches products. What happens?",
        [
            new("error", "The search fails with an error", true, "Outside Development there's no fallback, on purpose: the misconfiguration shows at once."),
            new("like", "It falls back to a name match", false, "Only in Development."),
            new("empty", "It returns no products", false, "It doesn't get that far: `SearchProducts` fails before it searches.")
        ]));

    public static readonly GuideStop Embed = new("embed", "Embed()", BitIconName.Processing, "Embed(): a product becomes one vector",
        "Several texts of a product, each weighted by how much it says, blended into one normalized vector.",
        [
            new GuideText("A product is several texts, and some say more about it than others. `Embed` sends them all to the generator in one request, then blends their vectors by weight into one:"),
            new GuideVisual(SemanticSearchVisuals.Recipe),
            new GuideCode(SemanticSearchFacts.EmbedInputs),
            new GuideList(
                "The Id, the name and the category weigh most, 0.9; then the summary 0.8, the description 0.7, each highlight 0.6, and each specification and picture's alt text 0.5. Those are sent only when they have text.",
                "`ShortId` is the product's short number, the one in its page's address, so a search by that number can find it.",
                "It loads the product's category first, as its name is one of the texts."),
            new GuideCode(SemanticSearchFacts.EmbedCombine),
            new GuideList(
                "Each vector is multiplied by its weight and summed, number by number. Vectors of different lengths throw.",
                "The sum is then L2-normalized, scaled to a length of 1, so cosine distances stay stable whatever the number of texts."),
            .. SemanticSearchFacts.EmbedCallers
        ],
        new("tags", "Products get a Tags field that search should understand. What do you change?",
        [
            new("embed", "Add Tags as an input with a weight in Embed, then save the products again", true, "Only what Embed sends reaches the vector, and stored vectors keep the old recipe until they're embedded again."),
            new("search", "Add the tags to the search query in SearchProducts", false, "That changes the search's vector, not the products'."),
            new("nothing", "Nothing: the vector covers every column", false, "It covers only the texts Embed sends.")
        ]));

    public static readonly GuideStop Search = new("search", "SearchProducts()", BitIconName.SearchData, "SearchProducts(): closest in meaning first",
        "The query becomes a vector too: the database keeps the products it names and the ones close to it, closest first.",
        [
            new GuideText("A search turns the user's words into a vector with the same generator, then lets the database compare it with every product's:"),
            new GuideCode(SemanticSearchFacts.SearchQuery),
            new GuideList(
                "A number finds the product it belongs to, and products whose name holds what was typed come first: a number and half a word have no meaning to be close to.",
                $"The rest are the products closer than `DISTANCE_THRESHOLD`, `{SemanticSearchFacts.DistanceThreshold}`, ordered by distance: the closest match first.",
                "With `clearlyCloserOnly`, for a list that somebody reads to its end, they are also closer than the average product by `AVERAGE_MARGIN`: anything typed is a bit close to every product.",
                SemanticSearchFacts.DistanceFunction,
                "The threshold is one number for every model, while each model spreads its distances differently: after changing models, try a few real searches and tune `DISTANCE_THRESHOLD` and `AVERAGE_MARGIN`.",
                "It returns an `IQueryable`: the caller adds its filters and paging, and all of it runs as one query.",
                "In Development with the flag off, it matches the words with each product's name and category, and the products that hold most of them come first."),
            .. SemanticSearchFacts.SearchCallers
        ],
        new("orderby", "You add .OrderBy(p => p.Name) to what SearchProducts returns. What do users lose?",
        [
            new("relevance", "The closest matches coming first", true, "The order is the relevance: the same products come back, the best one anywhere in the list."),
            new("threshold", "Nothing: the threshold still filters", false, "It still filters, but the best match may land last."),
            new("sql", "The query stops running in the database", false, "OrderBy translates to SQL fine; the relevance order is what goes.")
        ]));

    public static readonly GuideStop TryIt = new("try", "Try it", BitIconName.ProcessingRun, "Try it: from the switch to the first match",
        "Seeded products have no vectors; a product saved through the api has one.",
        [
            new GuideCallout(true, "Seeded products have no embeddings", "The products the project seeds go into the database through `HasData`, EF Core's seed data, never through `Embed`, so they have no vector and only their names and numbers find them. Only products created or updated through the api get one."),
            new GuideText("To see it work end to end, each step and why:"),
            new GuideList(
                SemanticSearchFacts.StartEndpointStep,
                "Match the column to the model: `vector(768)` fits both models the settings name.",
                "Set `IsEmbeddingEnabled` to `true`: the column exists, and the Development fallback is off.",
                $"Add a migration with `bit migration add <MigrationName>` and run the app, which applies it in Development{SemanticSearchFacts.ExtensionStep}.",
                SemanticSearchFacts.SaveProductStep,
                SemanticSearchFacts.SearchProductStep),
            new GuideText(SemanticSearchFacts.SeededFix)
        ],
        new("seeded", "Everything is on and the generator answers, but a search for the Reading floor lamp in other words finds nothing. Why?",
        [
            new("seeded", "It's seeded: it has no vector until it's saved through the api", true, "HasData never calls Embed, and a product with no vector is never close to anything: only its name or its number finds it."),
            new("threshold", "The threshold is too strict: raise it", false, "No distance helps a product with no vector."),
            new("migration", "The migration didn't run", false, "Then the search would fail on a missing column, not find nothing.")
        ]));

    public static readonly GuideStop Scale = new("scale", "At scale", BitIconName.SpeedHigh, "At scale: cost, hybrid search and DiskANN",
        "Vector search costs more than keywords; with millions of vectors, an approximate index and a rerank keep it fast and accurate.",
        [
            new GuideText("Vector search costs more than keyword search: a call to the model for every search and every product saved, and vector math in a database recent enough to have it."),
            new GuideCallout(false, "Hybrid: keywords first", "A fast full-text search first, and the vector search only when it finds too few, balances speed and understanding. The comment in `SearchProducts` suggests the same."),
            new GuideText("With millions of vectors, in SQL Server or PostgreSQL, use a DiskANN index: an approximate nearest neighbor (ANN) index kept on disk, fast at the price of a little accuracy. To keep its recall, the share of the true nearest products it finds, high, don't just order and take: rerank in two steps."),
            new GuideVisual(SemanticSearchVisuals.Rerank),
            .. SemanticSearchFacts.DiskAnn,
            new GuideList(
                "Why it works: DiskANN compresses vectors (quantization: each vector stored as a short approximate code) to be fast.",
                "Fetching a larger candidate list, 50, makes up for its approximation errors.",
                "Sorting those 50 by exact distance makes the final 10 accurate.",
                "Check the query's execution plan: it should show the index used for the candidates."),
            new GuideCallout(true, "Filters move inside the method", "The reranking query takes its rows itself, so the rest of the filters, such as a price limit, go before its first `Take`, inside the method, rather than on the `IQueryable` its caller gets back. A caller that counts and pages, or filters by price, then sees only the final results: move that work in too.")
        ],
        new("candidates", "The reranking query fetches 50 candidates to return 10. Why?",
        [
            new("recall", "The index is approximate: extra candidates make up for what it misses", true, "Then the exact sort picks the true top 10 among them."),
            new("page", "50 is the index's page size", false, "It's your choice: more candidates, better recall, a little slower."),
            new("paging", "So the caller can page through five pages", false, "Only the final 10 come back; the other 40 are dropped after the rerank.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Approaches, Embeddings, Generator, Dimensions, Enable, Embed, Search, TryIt, Scale];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Search, "Vector search finds by meaning; it's overkill for plain catalogs, worth it for large, multilingual or fuzzy text."),
        new(BitIconName.Globe, $"Close vectors mean close meanings; SearchProducts keeps cosine distances under {SemanticSearchFacts.DistanceThreshold}, closest first."),
        new(BitIconName.Plug, "One generator from the AI settings: `AI:OpenAI:EmbeddingApiKey` first, else the Hugging Face endpoint, else none."),
        new(BitIconName.Database, "The vector column's size must match the model: 768 for both models the settings name."),
        new(BitIconName.PowerButton, "IsEmbeddingEnabled turns the column on; add a migration. Off, only Development falls back to a name match."),
        new(BitIconName.Processing, "Embed blends a product's texts by weight into one normalized vector, before the product is saved."),
        new(BitIconName.SearchData, "SearchProducts returns an IQueryable ordered by relevance; don't reorder it."),
        new(BitIconName.ProcessingRun, "Seeded products have no vectors until they're saved through the api."),
        new(BitIconName.SpeedHigh, "At scale: hybrid search, a DiskANN index, and a rerank of 50 candidates down to 10.")
    ];
}
