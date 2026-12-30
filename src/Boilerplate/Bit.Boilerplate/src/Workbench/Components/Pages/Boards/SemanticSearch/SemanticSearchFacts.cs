//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.SemanticSearch;

/// <summary>A search to try in the distance visual: what the user types, and why it is worth trying.</summary>
public sealed record SemanticSearchQuery(string Text, string Note);

/// <summary>
/// A seeded product in the distance visual: its name, what its text says, its cosine distance to each of
/// <see cref="SemanticSearchFacts.Queries"/> in that order, and whether its name contains each query, as the Development
/// fallback's name match would see it.
/// </summary>
public sealed record SemanticSearchProduct(string Name, string About, double[] Distances, bool[] NameMatches);

/// <summary>An input of Embed: the text it sends for one of the seeded products, its weight, and whether it is sent only when present.</summary>
public sealed record SemanticSearchInput(string Label, string Text, string Weight, bool WhenPresent = false);

/// <summary>A stage of the DiskANN reranking query: what it holds and how it was picked.</summary>
public sealed record SemanticSearchStage(string Count, string What, string How);

/// <summary>
/// What the semantic search board shows, read from the code it points at. The feature exists only on PostgreSQL and SQL
/// Server with the Admin or Sales module, so the board does too; the vector type, the distance function, the database
/// server and DiskANN follow the database, the local embedding endpoint follows aspire, and who calls Embed and
/// SearchProducts follows the module. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class SemanticSearchFacts
{
    public const string Title = "RAG: semantic search with vector embeddings";
    public const string Lead = "How the project finds products by meaning rather than by keyword, how to turn it on, and how to take it to production and to millions of rows.";
    public const string Summary = "How products are found by meaning: embeddings, the embedding generator, the vector column and its size, IsEmbeddingEnabled, Embed, SearchProducts, seeded data and DiskANN, stop by stop.";

    public const string ApiFolder = "src/Server/Boilerplate.Server.Api";
    public const string ServiceFile = ApiFolder + "/Features/Products/ProductEmbeddingService.cs";
    public const string ProductFile = ApiFolder + "/Features/Products/Product.cs";
    public const string ConfigurationFile = ApiFolder + "/Features/Products/ProductConfiguration.cs";
    public const string ControllerFile = ApiFolder + "/Features/Products/ProductController.cs";
    public const string ChatbotToolsFile = ApiFolder + "/Infrastructure/SignalR/AppChatbot.Tools.cs";
    public const string DbContextFile = ApiFolder + "/Infrastructure/Data/AppDbContext.cs";
    public const string ProgramServicesFile = ApiFolder + "/Program.Services.cs";
    public const string AppSettingsFile = ApiFolder + "/appsettings.json";
    public const string HealthCheckFile = ApiFolder + "/Infrastructure/HealthChecks/AIEmbeddingHealthCheck.cs";
    public const string AppHostProgramFile = "src/Server/Boilerplate.Server.AppHost/Program.cs";
    public const string AppHostExtensionsFile = "src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs";

    public const string DistanceThreshold = "0.45";

    public static readonly GuideExcerpt ServiceSummary = new(ServiceFile, """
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
        """, [5, 7, 17]);

    public static readonly GuideExcerpt EmbeddingSample = new("Embeddings, for illustration", """
        "laptop computer" → [0.23, -0.45, 0.78, ..., 0.12]  (768 dimensions)
        "notebook PC"     → [0.25, -0.43, 0.80, ..., 0.14]  (768 dimensions)
        "apple fruit"     → [-0.67, 0.34, -0.21, ..., 0.89] (768 dimensions)
        """, [1, 2]);

    /// <summary>The searches the distance visual offers.</summary>
    public static readonly SemanticSearchQuery[] Queries =
    [
        new("lamp", "a keyword that is in some names"),
        new("something to read by in the evening", "words that are in no name"),
        new("sac à dos", "French, for a backpack")
    ];

    /// <summary>
    /// A few of the seeded products and how far each sits from each search. The distances are made up to show the idea, not
    /// measured with a model; the French search assumes a multilingual one.
    /// </summary>
    public static readonly SemanticSearchProduct[] Products =
    [
        new("Reading floor lamp", "a steel lamp whose head turns to wherever you sit with a book", [0.21, 0.24, 0.81], [true, false, false]),
        new("Tripod table lamp", "a linen shade and a light that is easy on the eyes", [0.24, 0.38, 0.80], [true, false, false]),
        new("Matte pendant light", "a plain metal shade for over the desk or the hall", [0.37, 0.58, 0.82], [false, false, false]),
        new("City backpack", "a light black backpack for the commute", [0.79, 0.77, 0.26], [false, false, false]),
        new("Leather day backpack", "soft leather with a pocket for a laptop", [0.80, 0.74, 0.29], [false, false, false]),
        new("Potted aloe", "a living aloe that asks for light and a little water", [0.72, 0.83, 0.85], [false, false, false])
    ];

    /// <summary>What Embed sends for the seeded Reading floor lamp, in order.</summary>
    public static readonly SemanticSearchInput[] Inputs =
    [
        new("Id", "Id: 10015", "0.9"),
        new("Name", "Name: Reading floor lamp", "0.9"),
        new("Summary", "A steel lamp whose head turns to wherever you sit with a book.", "0.8", WhenPresent: true),
        new("Description", "A heavy base keeps it standing where children and dogs run.", "0.7", WhenPresent: true),
        new("Each highlight", "A foot switch, so nobody has to get up", "0.6", WhenPresent: true),
        new("Each specification", "Height: 146 cm", "0.5", WhenPresent: true),
        new("Each picture's alt text", "what the picture shows", "0.5", WhenPresent: true),
        new("Category", "Lighting", "0.9")
    ];

    /// <summary>The reranking query's stages, from every vector to the results.</summary>
    public static readonly SemanticSearchStage[] Stages =
    [
        new("all", "Every product's vector", "too many to compare one by one"),
        new("50", "Candidates (CANDIDATE_COUNT)", "the DiskANN index, approximate and fast"),
        new("10", "Results (FINAL_RESULT_COUNT)", "the candidates sorted again by exact distance")
    ];

    public static readonly GuideExcerpt Registration = new(ProgramServicesFile, """
        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.EmbeddingApiKey) is false)
        {
            services.AddEmbeddingGenerator(sp => new OpenAI.Embeddings.EmbeddingClient(model: appSettings.AI.OpenAI.EmbeddingModel, credential: new(appSettings.AI.OpenAI.EmbeddingApiKey), options: new()
            {
                Endpoint = appSettings.AI.OpenAI.EmbeddingEndpoint,
                Transport = new HttpClientPipelineTransport(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI"))
            }).AsIEmbeddingGenerator(defaultModelDimensions: 768))
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
        }
        else if (string.IsNullOrWhiteSpace(appSettings.AI?.HuggingFace?.EmbeddingEndpoint) is false)
        {
            services.AddEmbeddingGenerator(sp => new Microsoft.SemanticKernel.Connectors.HuggingFace.HuggingFaceEmbeddingGenerator(
                  new Uri(appSettings.AI.HuggingFace.EmbeddingEndpoint),
                  apiKey: appSettings.AI.HuggingFace.EmbeddingApiKey,
                  httpClient: sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI"), loggerFactory: sp.GetRequiredService<ILoggerFactory>()))
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
        }
        """, [1, 3, 5, 11, 14, 15]);

    public static readonly GuideExcerpt OpenAiSettings = new(AppSettingsFile, """
        "OpenAI": {
            "EmbeddingModel": "google/gemini-embedding-2",
            "EmbeddingApiKey": null,
            "EmbeddingEndpoint": "https://openrouter.ai/api/v1",
            "OpenAI_Comment": "Chat, embedding and speech are separate deployments: each might carry its own model, endpoint and key."
        },
        """, [2, 3, 4]);

    //#if (aspire == true)
    /// <summary>Where the Hugging Face endpoint runs on a developer's machine: the app host's embedding resource.</summary>
    public static readonly GuidePart[] LocalEndpoint =
    [
        new GuideText("Out of the box `AI:OpenAI:EmbeddingApiKey` is empty and the Hugging Face endpoint is set, so the Hugging Face generator is the one you get. In development the AppHost runs that endpoint as its `embedding` resource, a Text Embeddings Inference container (Hugging Face's server for embedding models) with `Alibaba-NLP/gte-multilingual-base`, and points the server at it, replacing the shipped `http://localhost:7400` with the container's own address:"),
        new GuideCode(new(AppHostExtensionsFile, """
            public IResourceBuilder<ContainerResource> AddTextEmbeddingsInference()
            {
                return builder.AddContainer("embedding", "ghcr.io/huggingface/text-embeddings-inference", RuntimeInformation.OSArchitecture is Architecture.Arm64 ? "cpu-arm64-1.10" : "cpu-1.10")
                    .WithArgs("--model-id", "Alibaba-NLP/gte-multilingual-base")
                    .WithVolume("tei-data", "/data")
                    .WithHttpEndpoint(targetPort: 80)
                    .WithExplicitStart();
            }
            """, [3, 4, 7])),
        new GuideCode(new(AppHostProgramFile, $$"""
            var embedding = builder.ExecutionContext.IsRunMode ? builder.AddTextEmbeddingsInference() : null;

            if (embedding is not null)
            {
                {{AspireFacts.ApiProject}}.WithEnvironment("AI__HuggingFace__EmbeddingEndpoint", embedding.GetEndpoint("http"));
            }
            """, [1, 5])),
        new GuideCallout(true, "It doesn't start on its own", "`WithExplicitStart` leaves the container stopped: start `embedding` from the Aspire dashboard, and until you do, every call to the generator fails. It exists only while the app runs on your machine; a published server takes its embeddings from the provider its settings name.")
    ];

    public static readonly GuideExcerpt HuggingFaceSettings = new(AppSettingsFile, """
        "HuggingFace": {
            "EmbeddingApiKey": null,
            "EmbeddingEndpoint": "http://localhost:7400"
        }
        """, [3]);

    public const string StartEndpointStep = "Start the generator: the `embedding` resource in the Aspire dashboard, or set `AI:OpenAI:EmbeddingApiKey`. `Embed` and every search call it.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    /// <summary>Where the Hugging Face endpoint runs on a developer's machine: a container started by hand.</summary>
    public static readonly GuidePart[] LocalEndpoint =
    [
        new GuideText("Out of the box `AI:OpenAI:EmbeddingApiKey` is empty and the Hugging Face endpoint is set, so the Hugging Face generator is the one you get. The shipped endpoint, `http://localhost:7400`, is the Text Embeddings Inference container (Hugging Face's server for embedding models) that the comment beside it runs, with `Alibaba-NLP/gte-multilingual-base`:"),
        new GuideCallout(true, "Nothing listens until you start it", "Run the command in the comment once; until that container answers, every call to the generator fails.")
    ];

    public static readonly GuideExcerpt HuggingFaceSettings = new(AppSettingsFile, """
        "HuggingFace": {
            "EmbeddingApiKey": null,
            "EmbeddingModel_Comment": "Run locally using `docker run -d --restart unless-stopped --name tei-embedding -p 7400:80 -v tei_data:/data ghcr.io/huggingface/text-embeddings-inference:cpu-1.10 --model-id Alibaba-NLP/gte-multilingual-base`, or with the image's cpu-arm64-1.10 on an ARM computer, such as a Mac",
            "EmbeddingEndpoint": "http://localhost:7400"
        }
        """, [3, 4]);

    public const string StartEndpointStep = "Start the generator: the container from the comment in `appsettings.json`, or set `AI:OpenAI:EmbeddingApiKey`. `Embed` and every search call it.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt ColumnConfiguration = new(ConfigurationFile, """
        if (AppDbContext.IsEmbeddingEnabled)
        {
            builder.Property(p => p.Embedding).HasColumnType("vector(768)"); // What gte-multilingual-base returns, and what Program.Services.cs asks a hosted model for.
        }
        else
        {
            builder.Ignore(p => p.Embedding);
        }
        """, [1, 3, 7]);

    //#if (database == "PostgreSQL")
    public const string DatabaseName = "PostgreSQL";

    public static readonly GuideExcerpt EmbeddingProperty = new(ProductFile, """
        public Pgvector.Vector? Embedding { get; set; }
        """, []);

    public static readonly GuideExcerpt SearchQuery = new(ServiceFile, """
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

            var value = new Pgvector.Vector(embeddedSearchQuery.Vector);
            return dbContext.Products
                .Where(p => p.SearchText.Contains(text)
                    || (p.Embedding!.CosineDistance(value) < DISTANCE_THRESHOLD
                        && (clearlyCloserOnly == false || p.Embedding!.CosineDistance(value) < dbContext.Products.Average(other => other.Embedding!.CosineDistance(value)) - AVERAGE_MARGIN)))
                .OrderByDescending(p => p.SearchText.Contains(text)) // Half a word has no meaning to be close to.
                .ThenBy(p => p.Embedding!.CosineDistance(value));
        }
        """, [3, 4, 9, 11, 13]);

    public const string DistanceFunction = "On PostgreSQL the distance is pgvector's `CosineDistance`, from Pgvector.EntityFrameworkCore.";

    public static readonly GuidePart[] FlagParts =
    [
        new GuideText("On PostgreSQL the flag also declares the `vector` extension, so the migration that adds the column creates it too:"),
        new GuideCode(new(DbContextFile, """
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);

                if (IsEmbeddingEnabled)
                {
                    modelBuilder.HasPostgresExtension("vector");
                }
            """, [5, 7]))
    ];

    public const string ExtensionStep = "; on PostgreSQL it also creates the `vector` extension, which the server must have installed";

    public static readonly GuidePart[] DiskAnn =
    [
        new GuideText("The guide's example is for Azure Database for PostgreSQL, whose `pg_diskann` extension adds the index. The `pgvector/pgvector` image the project runs locally doesn't have it. First, in `AppDbContext.OnModelCreating`, declare it beside pgvector's:"),
        new GuideCode(new("Step A: AppDbContext.cs", """
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.HasPostgresExtension("vector");

                modelBuilder.HasPostgresExtension("pg_diskann");
            }
            """, [5])),
        new GuideText("Then, in the entity's configuration such as `ProductConfiguration.cs`, the index: `diskann` as its method, cosine as its operator class to match the search, and product quantization on, so it copes with vectors of many dimensions. The column's size still follows your model:"),
        new GuideCode(new("Step B: ProductConfiguration.cs", """
            public void Configure(EntityTypeBuilder<Product> builder)
            {
                builder.Property(p => p.Embedding)
                       .HasColumnType("vector(768)");

                builder.HasIndex(p => p.Embedding)
                       .HasMethod("diskann")
                       .HasOperators("vector_cosine_ops")
                       .HasStorageParameter("product_quantized", true);
            }
            """, [6, 7, 8, 9])),
        new GuideText("A plain order-and-take works, but it is slow or less accurate on a heavily compressed index:"),
        new GuideCode(new("The standard query", """
            var value = new Pgvector.Vector(embeddedSearchQuery.Vector);
            return dbContext.Products
                .Where(p => p.Embedding!.CosineDistance(value!) < DISTANCE_THRESHOLD)
                .OrderBy(p => p.Embedding!.CosineDistance(value!))
                .Take(10);
            """, [4, 5])),
        new GuideText("The reranking query takes the candidates through the index, then sorts them again by exact distance. Written as a subquery like this, it leads the database to use the index for the coarse pass and sort only the few rows left:"),
        new GuideCode(new("The reranking query", """
            var value = new Pgvector.Vector(embeddedSearchQuery.Vector);
            return dbContext.Products
                .Where(p => p.Embedding!.CosineDistance(value!) < DISTANCE_THRESHOLD)
                .OrderBy(p => p.Embedding!.CosineDistance(value!))
                .Take(CANDIDATE_COUNT)
                .OrderBy(p => p.Embedding!.CosineDistance(value!))
                .Take(FINAL_RESULT_COUNT);
            """, [5, 6, 7])),
        new GuideText("[Microsoft's guide to reranking with pg_diskann](https://learn.microsoft.com/en-us/azure/postgresql/extensions/how-to-use-pgdiskann#improve-accuracy-when-using-pq-with-vector-reranking) has the details.")
    ];

    public static readonly BoardSource DiskAnnSource = new("Azure Database for PostgreSQL: improve accuracy with vector reranking", "https://learn.microsoft.com/en-us/azure/postgresql/extensions/how-to-use-pgdiskann#improve-accuracy-when-using-pq-with-vector-reranking", "2026-12-05");
    //#elif (database == "SqlServer")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseName = "SQL Server";

    public static readonly GuideExcerpt EmbeddingProperty = new(ProductFile, """
        public Microsoft.Data.SqlTypes.SqlVector<float>? Embedding { get; set; }
        """, []);

    public static readonly GuideExcerpt SearchQuery = new(ServiceFile, """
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

            var value = new Microsoft.Data.SqlTypes.SqlVector<float>(embeddedSearchQuery.Vector);
            return dbContext.Products
                .Where(p => p.SearchText.Contains(text)
                    || (p.Embedding.HasValue && EF.Functions.VectorDistance("cosine", p.Embedding.Value, value) < DISTANCE_THRESHOLD
                        && (clearlyCloserOnly == false || EF.Functions.VectorDistance("cosine", p.Embedding.Value, value) < dbContext.Products.Where(other => other.Embedding.HasValue).Average(other => EF.Functions.VectorDistance("cosine", other.Embedding!.Value, value)) - AVERAGE_MARGIN)))
                .OrderByDescending(p => p.SearchText.Contains(text)) // Half a word has no meaning to be close to.
                .ThenBy(p => EF.Functions.VectorDistance("cosine", p.Embedding!.Value, value));
        }
        """, [3, 4, 9, 11, 13]);

    public const string DistanceFunction = "On SQL Server the distance is `EF.Functions.VectorDistance(\"cosine\", ...)`, and products with no vector are skipped first.";

    public static readonly GuidePart[] FlagParts = [];

    public const string ExtensionStep = "";

    public static readonly GuidePart[] DiskAnn =
    [
        new GuideText("The guide's DiskANN example is written for Azure Database for PostgreSQL. On SQL Server 2025 the same kind of index is `CREATE VECTOR INDEX ... WITH (METRIC = 'cosine', TYPE = 'DiskANN')`, which you add in a migration's SQL. It's a preview feature there, turned on with the `PREVIEW_FEATURES` database scoped configuration, and the approximate search runs through the `VECTOR_SEARCH` function: an `ORDER BY` on `VectorDistance`, as `SearchProducts` does, stays an exact scan of every row."),
        new GuideText("The idea of the two steps holds on any approximate index: ask it for more candidates than you need, then sort those again by exact distance. [CREATE VECTOR INDEX](https://learn.microsoft.com/sql/t-sql/statements/create-vector-index-transact-sql) and [VECTOR_SEARCH](https://learn.microsoft.com/sql/t-sql/functions/vector-search-transact-sql) have the syntax.")
    ];

    public static readonly BoardSource DiskAnnSource = new("CREATE VECTOR INDEX (Transact-SQL)", "https://learn.microsoft.com/sql/t-sql/statements/create-vector-index-transact-sql", "2026-12-05");
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // The database server the app runs on, and what makes it able to search vectors.
    //#if (database == "PostgreSQL" && aspire == true)
    public const string DatabaseServer = "PostgreSQL needs the `pgvector` extension installed in the server: declaring it isn't installing it. The AppHost already runs `pgvector/pgvector:pg19`, an image that ships it.";

    public static readonly GuideExcerpt Flag = new(DbContextFile, """
        public static readonly bool IsEmbeddingEnabled = false;
        """, []);
    //#elif (database == "PostgreSQL")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseServer = "PostgreSQL needs the `pgvector` extension installed in the server: declaring it isn't installing it. Use an image that ships it, such as `pgvector/pgvector:pg19`, which the command in the comment above the flag runs.";

    public static readonly GuideExcerpt Flag = new(DbContextFile, """
        // In order to enable embedding, the `pgvector` extension must be installed in your PostgreSQL.
        // The following command runs the postgreSQL container with the `pgvector` extension:
        // docker run -d --name postgres -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=BoilerplateDb -p 5432:5432 -v pgdata:/var/lib/postgresql --restart unless-stopped pgvector/pgvector:pg19
        public static readonly bool IsEmbeddingEnabled = false;
        """, [4]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (aspire == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseServer = "The database must be SQL Server 2025 or later, the first version with native vector search. The AppHost already runs `mssql/server:2025-latest`.";

    public static readonly GuideExcerpt Flag = new(DbContextFile, """
        public static readonly bool IsEmbeddingEnabled = false;
        """, []);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseServer = "The database must be SQL Server 2025 or later, the first version with native vector search.";

    public static readonly GuideExcerpt Flag = new(DbContextFile, """
        public static readonly bool IsEmbeddingEnabled = false;
        """, []);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt EmbedInputs = new(ServiceFile, """
        public async Task Embed(Product product, CancellationToken cancellationToken)
        {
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
            // ...
        """, [3, 4, 12, 13, 16, 20, 22, 23, 24, 25, 29]);

    public static readonly GuideExcerpt EmbedCombine = new(ServiceFile, """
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
        """, [15, 20, 25, 29]);

    //#if (module == "Admin")
    /// <summary>Who calls Embed: the products api, on every create and update.</summary>
    public static readonly GuidePart[] EmbedCallers =
    [
        new GuideText("`ProductController` calls it in `Create` and `Update`, after validation and before `SaveChanges`, so the vector is saved with the row:"),
        new GuideCode(new(ControllerFile, """
            await DbContext.Products.AddAsync(entityToAdd, cancellationToken);

            await Validate(entityToAdd, cancellationToken);

            await productEmbeddingService.Embed(entityToAdd, cancellationToken);

            await DbContext.SaveChangesAsync(cancellationToken);
            """, [5])),
        new GuideCallout(true, "With embeddings on, a save needs the generator", "Every product created or updated calls the generator. If it doesn't answer, `Embed` throws and the product isn't saved.")
    ];

    public const string SaveProductStep = "Open a product on the Products page (`/products`), edit it and save it: `Update` calls `Embed`, so it now has a vector.";
    public const string SearchProductStep = "Search for it in the Products page's search box, in other words than its name.";
    public const string SeededFix = "To give the seeded products vectors, update each one through the api, as saving it on the Products page does; for many products, or after changing what `Embed` sends or the model, write a one-off pass that loads each product, calls `Embed` and saves.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    /// <summary>Who calls Embed in a Sales project: nothing yet, as nothing there writes products.</summary>
    public static readonly GuidePart[] EmbedCallers =
    [
        new GuideCallout(true, "Nothing calls it here yet", "A Sales project has no api that writes products: `ProductController` comes with the Admin module. So nothing calls `Embed`, and with embeddings on no product has a vector until the code that adds or edits products calls it before it saves.")
    ];

    public const string SaveProductStep = "Save products through code that calls `Embed` before `SaveChanges`, as nothing in a Sales project writes products yet.";
    //#if (signalR == true)
    public const string SearchProductStep = "Ask the AI chat panel for one of them, in other words than its name.";
    //#else
    public const string SearchProductStep = "Search for one of them, in other words than its name, from the code you call `SearchProducts` from.";
    //#endif
    public const string SeededFix = "To give the seeded products vectors, write a one-off pass that loads each product, calls `Embed` and saves.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>Who calls SearchProducts, for each module.</summary>
    public static readonly GuidePart[] SearchCallers =
    [
        //#if (module == "Admin")
        new GuideText("The Products page's search box calls `ProductController.SearchProducts`. It pages the client's OData query like every paged list, with `ToPagedResponse`, but ignores `$orderby`, which would undo the relevance order. The API controllers and OData board (`/boards/api-odata`) has the paging."),
        new GuideCode(new(ControllerFile, """
            [HttpGet("{searchQuery}")]
            public async Task<PagedResponse<ProductDto>> SearchProducts(string searchQuery, ODataQueryOptions<ProductDto> odataQuery, CancellationToken cancellationToken)
            {
                return await (await productEmbeddingService.SearchProducts(searchQuery, cancellationToken, clearlyCloserOnly: true)).Project()
                    .ToPagedResponse(odataQuery, cancellationToken, ignoreQueryOptions: AllowedQueryOptions.OrderBy);
            }
            """, [4, 5])),
        //#endif
        //#if (module == "Sales" && signalR == true)
        new GuideText("The home page's search box opens the AI chat panel, and the chatbot's `GetProductRecommendations` tool calls it, narrows by price and keeps the ten closest; the chat needs its own model configured, `AI:OpenAI:ChatApiKey`. That is the RAG of the title, retrieval-augmented generation: what the search retrieves is what the model answers from."),
        new GuideCode(new(ChatbotToolsFile, """
            var recommendedProducts = await (await productEmbeddingService.SearchProducts(searchQuery, context?.RequestAborted ?? default))
                .Where(p => p.IsPublished)
                .WhereIf(maxPrice.HasValue, p => p.Price <= maxPrice!.Value)
                .WhereIf(minPrice.HasValue, p => p.Price >= minPrice!.Value)
                .Take(10)
                .Project()
                // ...
            """, [1, 2, 3, 4, 5])),
        //#endif
        //#if (module == "Sales" && signalR != true)
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new GuideText("Nothing in this project calls it yet: the AI chat's product recommendations, its caller in a Sales project, come with SignalR. It's there for your own search."),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    ];

    public static readonly BoardSource[] Sources =
    [
        new(ServiceFile),
        new(ProductFile),
        new(ConfigurationFile),
        new(DbContextFile),
        new(ProgramServicesFile),
        new(AppSettingsFile),
        new(HealthCheckFile),
        //#if (aspire == true)
        new(AppHostProgramFile),
        new(AppHostExtensionsFile),
        //#endif
        //#if (module == "Admin")
        new(ControllerFile),
        //#endif
        //#if (module == "Sales" && signalR == true)
        new(ChatbotToolsFile),
        //#endif
        DiskAnnSource
    ];
}
