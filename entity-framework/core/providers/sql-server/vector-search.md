---
title: Microsoft SQL Server Database Provider - Vector Search - EF Core
description: Using vectors and embeddings to perform similarity search with the Entity Framework Core Microsoft SQL Server database provider
author: SamMonoRT
ms.date: 12/10/2026
uid: core/providers/sql-server/vector-search
---
# Vector search in the SQL Server EF Core Provider

> [!NOTE]
> Vector support was introduced in EF Core 10.0, and is only supported with SQL Server 2025 and above.

The SQL Server vector data type allows storing *embeddings*, which are representations of meaning that can be efficiently searched over for similarity, powering AI workloads such as semantic search and retrieval-augmented generation (RAG).

## Setting up vector properties

To use the `vector` data type, simply add a .NET property of type `SqlVector<float>` to your entity type, specifying the dimensions as follows:

### [Data Annotations](#tab/data-annotations)

```c#
public class Blog
{
    // ...

    [Column(TypeName = "vector(1536)")]
    public SqlVector<float> Embedding { get; set; }
}
```

### [Fluent API](#tab/fluent-api)

```c#
public class Blog
{
    // ...

    public SqlVector<float> Embedding { get; set; }
}

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Blog>()
        .Property(b => b.Embedding)
        .HasColumnType("vector(1536)");
}
```

***

Once your property is added and the corresponding column created in the database, you can start inserting embeddings. Embedding generation is done outside of the database, usually via a service, and the details for doing this are out of scope for this documentation. However, [the .NET Microsoft.Extensions.AI library](/dotnet/ai/microsoft-extensions-ai) contains [`IEmbeddingGenerator`](/dotnet/ai/microsoft-extensions-ai#create-embeddings), which is an abstraction over embedding generators that has implementations for the major providers.

Once you've chosen your embedding generator and set it up, use it to generate embeddings and insert them as follows:

```c#
IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator = /* Set up your preferred embedding generator */;

var embedding = await embeddingGenerator.GenerateVectorAsync("Some text to be vectorized");
context.Blogs.Add(new Blog
{
    Name = "Some blog",
    Embedding = new SqlVector<float>(embedding)
});
await context.SaveChangesAsync();
```

Once you have embeddings saved to your database, you're ready to perform vector similarity search over them.

### Loading vector properties

Starting with EF Core 11, vector properties are not loaded by default when querying entities, since vectors are typically large and are rarely needed to be read back. For example, `context.Blogs.ToListAsync()` generates the following SQL, which doesn't include the `Embedding` column:

```sql
SELECT [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
```

Prior to EF Core 11, vector properties were always loaded like any other property.

When you do need to read a vector back, project it explicitly:

<!--
var blogEmbeddings = await context.Blogs
    .Select(b => new { b.Id, b.Embedding })
    .ToListAsync();
-->
[!code-csharp[ProjectEmbedding](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=ProjectEmbedding)]

Alternatively, to always load a vector property as part of its entity, set <xref:Microsoft.EntityFrameworkCore.Metadata.IMutableProperty.IsAutoLoaded> to `true` in your model configuration:

<!--
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Blog>()
        .Property(b => b.Embedding)
        .Metadata.IsAutoLoaded = true;
}
-->
[!code-csharp[AutoLoaded](../../../../samples/core/SqlServer/VectorSearch/VectorSearchContext.cs?name=AutoLoaded)]

## Exact search with VECTOR_DISTANCE()

The [`EF.Functions.VectorDistance()`](xref:Microsoft.EntityFrameworkCore.SqlServerDbFunctionsExtensions.VectorDistance*) function translates to SQL Server's [`VECTOR_DISTANCE()`](/sql/t-sql/functions/vector-distance-transact-sql), which computes the *exact* distance between two vectors. First, use the same embedding generator you used for the stored vectors to create a <xref:Microsoft.Data.SqlTypes.SqlVector`1> from the query text:

```csharp
var queryText = "Find posts about Entity Framework";
var queryVector = new SqlVector<float>(await embeddingGenerator.GenerateVectorAsync(queryText));
```

Then use the query vector to find the closest matches:

<!--
var topSimilarBlogs = await context.Blogs
    .OrderBy(b => EF.Functions.VectorDistance("cosine", b.Embedding, queryVector))
    .Take(3)
    .ToListAsync();
-->
[!code-csharp[VectorDistance](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=VectorDistance)]

This function computes the distance between the query vector and every row in the table, then returns the closest matches. While this provides perfectly accurate results, it can be slow for large datasets because SQL Server must scan all rows and compute distances for each one.

> [!NOTE]
> The built-in support in EF 10 replaces the previous [EFCore.SqlServer.VectorSearch](https://github.com/efcore/EFCore.SqlServer.VectorSearch) extension, which allowed performing vector search before the `vector` data type was introduced. As part of upgrading to EF 10, remove the extension from your projects.

## Searching with VECTOR_SEARCH()

> [!NOTE]
> `VectorSearch()` and `WithApproximate()` were added in EF Core 11.

> [!WARNING]
> Not all SQL Server editions and versions support `VECTOR_SEARCH()` and vector indexes; see the [SQL Server `VECTOR_SEARCH()` documentation](/sql/t-sql/functions/vector-search-transact-sql) for details.
>
> The EF Core APIs for these features are experimental and may change in future releases; using them produces the `EF9105` diagnostic. To acknowledge this and suppress the diagnostic, use `#pragma warning disable EF9105` in your code, or add it to `<NoWarn>` in your project file:
>
> ```xml
> <PropertyGroup>
>   <NoWarn>$(NoWarn);EF9105</NoWarn>
> </PropertyGroup>
> ```

SQL Server's `VECTOR_SEARCH()` table-valued function retrieves rows based on vector similarity. Unlike `VECTOR_DISTANCE()` — which computes the distance between two specific vectors — `VECTOR_SEARCH()` searches an entire table for the most similar vectors to a given query vector.

Use the <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.VectorSearch*> extension method on your `DbSet`, and chain `OrderBy()`, `Take()`, and <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.WithApproximate*> to perform an approximate nearest neighbor (ANN) search that uses a [vector index](#vector-indexes):

<!--
var results = await context.Blogs
    .VectorSearch(b => b.Embedding, queryVector, "cosine")
    .OrderBy(r => r.Distance)
    .Take(5)
    .WithApproximate()
    .ToListAsync();

foreach (var result in results)
{
    Console.WriteLine($"Blog {result.Value.Id} with distance {result.Distance}");
}
-->
[!code-csharp[VectorSearch](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=VectorSearch)]

This translates to the following SQL:

```sql
SELECT TOP(@p1) WITH APPROXIMATE [b].[Id], [b].[Name], [v].[Distance]
FROM VECTOR_SEARCH(
    TABLE = [Blogs] AS [b],
    COLUMN = [Embedding],
    SIMILAR_TO = @p,
    METRIC = 'cosine'
) AS [v]
ORDER BY [v].[Distance]
```

`VectorSearch()` returns <xref:Microsoft.EntityFrameworkCore.VectorSearchResult`1>, which allows you to access both the entity (<xref:Microsoft.EntityFrameworkCore.VectorSearchResult`1.Value>) and the computed distance (<xref:Microsoft.EntityFrameworkCore.VectorSearchResult`1.Distance>):

<!--
var searchResults = await context.Blogs
    .VectorSearch(b => b.Embedding, queryVector, "cosine")
    .Where(r => r.Distance < 0.05)
    .OrderBy(r => r.Distance)
    .Select(r => new { Blog = r.Value, r.Distance })
    .Take(3)
    .WithApproximate()
    .ToListAsync();
-->
[!code-csharp[VectorSearchWithFilter](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=VectorSearchWithFilter)]

This allows you to filter on the similarity score, present it to users, etc.

### WithApproximate()

`WithApproximate()` instructs SQL Server to use the vector index for approximate nearest neighbor (ANN) search, which provides significantly better performance for large datasets. It causes `WITH APPROXIMATE` to be added to the SQL `TOP` clause. `WithApproximate()` must be called after `Take()`, which specifies the number of results to return. To skip results, call `Skip()` after `WithApproximate()` (`Take().WithApproximate().Skip()`); `Skip().Take().WithApproximate()` isn't supported.

Without `WithApproximate()`, the query performs an exact k-nearest neighbor (kNN) search that scans all rows, without using the vector index:

<!--
// Exact kNN search (no vector index used)
var blogs = await context.Blogs
    .VectorSearch(b => b.Embedding, queryVector, "cosine")
    .OrderBy(r => r.Distance)
    .Take(5)
    .ToListAsync();
-->
[!code-csharp[ExactVectorSearch](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=ExactVectorSearch)]

EF logs the <xref:Microsoft.EntityFrameworkCore.Diagnostics.SqlServerEventId.VectorSearchWithoutApproximateIndexWarning> warning for such queries.

### Vector indexes

To use approximate search with `WithApproximate()`, you must create a vector index on your vector column. Use the <xref:Microsoft.EntityFrameworkCore.SqlServerEntityTypeBuilderExtensions.HasVectorIndex*> method in your model configuration, specifying the distance metric with <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.SqlServerVectorIndexBuilder`1.HasMetric*> (the metric is required):

<!--
modelBuilder.Entity<Blog>()
    .HasVectorIndex(b => b.Embedding)
    .HasMetric("cosine");
-->
[!code-csharp[VectorIndex](../../../../samples/core/SqlServer/VectorSearch/VectorSearchContext.cs?name=VectorIndex)]

This generates the following SQL in migrations:

```sql
CREATE VECTOR INDEX [IX_Blogs_Embedding] ON [Blogs]([Embedding]) WITH (METRIC = 'cosine');
```

The following distance metrics are supported for vector indexes:

Metric      | Description
----------- | -----------
`cosine`    | Cosine similarity (angular distance)
`euclidean` | Euclidean distance (L2 norm)
`dot`       | Dot product (negative inner product)

Choose the metric that best matches your embedding model and use case. Cosine similarity is commonly used for text embeddings, while euclidean distance is often used for image embeddings.

## Hybrid search

*Hybrid search* combines vector similarity search with traditional [full-text search](xref:core/providers/sql-server/full-text-search) to deliver more relevant results. Vector search excels at finding semantically similar content, while full-text search is better at exact keyword matching. By combining both approaches and using Reciprocal Rank Fusion (RRF) to merge the results, you can build more intelligent search experiences.

The full-text rank and the vector distance are on different scales (and a higher rank is better, while a lower distance is better), so they can't be meaningfully added together. RRF instead uses only each result's *position* in its list: a result at 1-based position *r* contributes `1 / (c + r)` to its score, where *c* is a constant (60 is commonly used), and the contributions from both lists are summed. Results that rank well in both searches end up at the top.

The following example uses the `queryText` and `queryVector` from the exact search example. It retrieves the top `k` results from each search and then fuses them on the client:

<!--
const int k = 20;

// 1. Full-text search: the top k articles, ordered by full-text rank
var fullTextResults = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>(queryText, topN: k),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .OrderByDescending(r => r.Rank)
    .Select(r => r.Article)
    .ToListAsync();

// 2. Vector (semantic) search: the top k articles, ordered by distance
var vectorResults = await context.Articles
    .VectorSearch(a => a.Embedding, queryVector, "cosine")
    .OrderBy(r => r.Distance)
    .Select(r => r.Value)
    .Take(k)
    .WithApproximate()
    .ToListAsync();

// 3. Reciprocal Rank Fusion (RRF): each list contributes 1 / (rrfConstant + rank) for every article it contains,
// where rank is the article's 1-based position in that list.
const int rrfConstant = 60;

var results = fullTextResults
    .Select((article, index) => (Article: article, Score: 1.0 / (rrfConstant + index + 1)))
    .Concat(vectorResults.Select((article, index) => (Article: article, Score: 1.0 / (rrfConstant + index + 1))))
    .GroupBy(r => r.Article.Id)
    .Select(g => (g.First().Article, Score: g.Sum(r => r.Score)))
    .OrderByDescending(r => r.Score)
    .Take(10)
    .Select(r => r.Article)
    .ToList();
-->
[!code-csharp[HybridSearch](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=HybridSearch)]

This code:

1. Performs a full-text search on `Article` with <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.FreeTextTable*>, returning the top `k` articles ordered by full-text rank.
2. Performs an approximate vector search on `Article` with `VectorSearch()`, returning the top `k` articles ordered by distance.
3. Calculates the RRF score of each article from its position in each list (an article that appears in only one list gets a contribution from that list only), and returns the 10 articles with the highest scores.

The two searches produce the following SQL:

```sql
SELECT [a].[Id], [a].[Contents], [a].[Title]
FROM [Articles] AS [a]
INNER JOIN FREETEXTTABLE([Articles], *, @p, @p1) AS [f] ON [a].[Id] = [f].[KEY]
ORDER BY [f].[RANK] DESC

SELECT TOP(@p1) WITH APPROXIMATE [a].[Id], [a].[Contents], [a].[Title]
FROM VECTOR_SEARCH(
    TABLE = [Articles] AS [a],
    COLUMN = [Embedding],
    SIMILAR_TO = @p,
    METRIC = 'cosine'
) AS [v]
ORDER BY [v].[Distance]
```

Since at most `k` rows are transferred from each search, fusing them on the client is cheap.
