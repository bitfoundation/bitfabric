# Search

## Purpose

Finding the app's data from what someone types, and giving an AI the data it answers from. There are four ways to search text, each smarter and costlier than the last: plain matching, the database's full-text search, vector search by meaning, and a hybrid of the two. Each kind of data is searched the cheapest way that finds it. An AI that answers from the app's data answers from what search retrieves, not from what its model remembers: retrieval-augmented generation, or RAG. New data that people or an AI must find builds on the search described here rather than getting a search of its own.

## Requirements

- **The cheapest way that finds it.** Exact codes, numbers and plain names are searched by keyword. Long texts, several languages, synonyms and related ideas are searched by meaning.
  - Acceptance: a part number is found with no call to a model; a row described in other words than its name is found by meaning.
- **A name is found however it is typed**: a person, a product or a category, in small or capital letters, with or without its accents and half-spaces, and with an Arabic or a Persian keyboard's ي and ك. Beside the name each row keeps a `SearchText`, the same text simplified by `ToSearchText`, and what somebody types is simplified the same way before the two are compared. A new kind of row that is searched by name gets one too. In a project with data in it already, a migration that adds the column has to fill it for the rows there are, or they aren't found until they're saved again.
  - Acceptance: `jose` finds José, and علی typed on a Persian keyboard finds علي typed on an Arabic one.
- **Hybrid search: keywords first.** Where both kinds of search matter, a full-text search runs first, and the vector search only when it finds too few. It isn't built yet.
- **RAG.** An AI searches through a tool, narrows the results with its own filters, keeps the closest ten, and only picks and orders them. The names, prices and links it shows come from the data.
<!--#if ((database == "PostgreSQL" || database == "SqlServer") && module == "Sales" && signalR == true)-->
  - The AI chat's product recommendations work this way (`GetProductRecommendations`, `ai-chat.md`). The assistant searches in English, with the shopper's own words after it: the first finds products by their words where embeddings are off, the second keeps what a translation loses.
<!--#endif-->
  - Acceptance: an answer names only rows the search returned.
<!--#if (database == "PostgreSQL" || database == "SqlServer")-->
<!--#if (module == "Admin" || module == "Sales")-->
- **Built so far: search by meaning over products** (`ProductEmbeddingService`, `products.md`).
  - It's off as shipped. `AppDbContext.IsEmbeddingEnabled` and a migration turn it on.
  - Each product saved then gets a vector blended from its short number, name, summary, highlights, specifications, description, pictures' alt texts and category.
  - A search returns the products whose name holds what was typed, then the ones closer than 0.45 in cosine distance, closest first, whatever order the list asks for. A number finds only the product it belongs to and the names that hold it.
<!--#if (module == "Admin")-->
  - The Products page's search box uses it. As somebody reads its list to the end, it holds only the products closer than the average one by 0.03: anything typed is a bit close to every product.
<!--#endif-->
  - It needs an embedding generator. An OpenAI-compatible one is used once `AI:OpenAI:EmbeddingApiKey` is set, and otherwise the Hugging Face endpoint `AI:HuggingFace:EmbeddingEndpoint`.
  - Both models the settings name are multilingual, so a shopper finds the products in their own language, whatever language the products are written in: `Alibaba-NLP/gte-multilingual-base` runs beside the app without a key, and `google/gemini-embedding-2` through Open Router answers better once it has one.
  - The vector column holds 768 numbers, what the first returns and what the second is asked for. The two models' vectors don't compare: after changing the model, every product is embedded again, and the distance is chosen again.
  - With it off, a search in Development finds the products whose name or category holds any of the words, however they are typed, those that hold the most first, and a search anywhere else fails, and the log names the setting.
  - Acceptance:
    - With it on, a saved product is found by a search worded unlike its name, and by one in another language than its texts.
    - A product is found by its number, and by a part of its name.
    - A save fails while the generator doesn't answer.
    - The sample products are seeded without vectors, so until they're saved again only their names and numbers find them.
<!--#else-->
- **Built so far: the parts of search by meaning.** The embedding generator (`AI:OpenAI:EmbeddingApiKey` or `AI:HuggingFace:EmbeddingEndpoint`) and `AppDbContext.IsEmbeddingEnabled` are there, but no data is searched by meaning yet.
<!--#endif-->
- **At scale, with millions of vectors**, the search moves to a DiskANN index on a managed Azure database, and reranks in two steps:
  - It takes 50 candidates through the index, sorts them again by exact distance and returns the best 10.
  - Filters, such as a price limit, apply before the candidates are taken, inside the search. The caller gets only the final results, so its counting and paging move inside too.
<!--#if (database == "PostgreSQL")-->
  - On PostgreSQL, the database is Azure Database for PostgreSQL flexible server, with the `pg_diskann` extension and product quantization. The `pgvector/pgvector` image the project runs locally has no `pg_diskann`, so development searches exactly.
<!--#else-->
  - On SQL Server, the database is Azure SQL Database, with `CREATE VECTOR INDEX ... TYPE = 'DiskANN'` and the `VECTOR_SEARCH` function. An `ORDER BY` on `VectorDistance` stays an exact scan of every row.
<!--#endif-->
  - Acceptance: the query's execution plan shows the index used for the candidates.
<!--#else-->
<!--#if (module == "Admin" || module == "Sales")-->
- **Built so far: product names that hold the words** (`products.md`).
<!--#endif-->
- **This database has no vector search.** Search is by keywords until the project moves to PostgreSQL or SQL Server.
<!--#endif-->

## Decisions

<!--#if (module == "Admin" || module == "Sales")-->
<!--#if (database == "PostgreSQL" || database == "SqlServer")-->
- **Products are searched by meaning, though a product list doesn't need it.** It's a working example, so a project sees how it's done for data that does.
- **With embeddings off, search outside Development fails loudly.** A server with them off, or with no generator, is misconfigured, and quietly worse results are what nobody notices.
<!--#endif-->
<!--#endif-->
- **Hybrid search runs keywords first.** A fast full-text search answers most searches, and the cost of a model is paid only when it finds too few. It balances speed against understanding.
- **An AI answers from retrieved rows, not from its model.** What a model remembers about the app's data is out of date or made up, and what search retrieves can be checked against the app.
<!--#if (database == "PostgreSQL" || database == "SqlServer")-->
- **Vectors live in the app's own database**, stored and indexed beside the rows they describe. There's no separate vector database to copy the data into, keep in step and pay for ([Azure Database for PostgreSQL as a vector store](https://learn.microsoft.com/azure/postgresql/azure-ai/generative-ai-vector-databases)).
- **DiskANN at scale, on Azure's managed databases.**
  - It keeps high recall and speed at millions of rows.
  - With product quantization it keeps more in memory, and it indexes up to 16,000 dimensions, where pgvector's HNSW stops at 2,000 ([pg_diskann](https://learn.microsoft.com/azure/postgresql/extensions/how-to-use-pgdiskann)).
<!--#if (database == "PostgreSQL")-->
  - On PostgreSQL, only Azure's flexible server has it.
<!--#else-->
  - On Azure SQL Database it is generally available and filters during the search, while on SQL Server 2025 it is a preview behind `PREVIEW_FEATURES` ([CREATE VECTOR INDEX](https://learn.microsoft.com/sql/t-sql/statements/create-vector-index-transact-sql)).
<!--#endif-->
  - Below that size, an exact search is fast enough.
- **The rerank takes 50 candidates to return 10.** The index is approximate: the extra candidates make up for what it misses, and the exact sort picks the true top 10 among them. More candidates give better recall and a slightly slower search.
<!--#endif-->

## Open questions

- Whether hybrid search should run both searches every time, fuse their lists by rank (Reciprocal Rank Fusion) and rerank them with a ranking model, rather than run keywords first. In [Microsoft's tests](https://learn.microsoft.com/azure/search/hybrid-search-overview) that is the most relevant, at the cost of a model call on every search.
