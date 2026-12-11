---
title: What's New in EF Core 11
description: Overview of new features in EF Core 11
author: SamMonoRT
ms.date: 12/10/2026
uid: core/what-is-new/ef-core-11.0/whatsnew
---

# What's New in EF Core 11

EF Core 11.0 (EF11) is the next release after EF Core 10.0 and is currently in development.

> [!TIP]
> You can run and debug into the samples by [downloading the sample code from GitHub](https://github.com/dotnet/EntityFramework.Docs). Each section below links to the source code specific to that section.

EF11 requires the .NET 11 SDK to build and requires the .NET 11 runtime to run. EF11 will not run on earlier .NET versions, and will not run on .NET Framework.

## Complex types

> [!TIP]
> For comprehensive documentation on complex types, see [Complex types](xref:core/modeling/complex-types).

<a name="complex-types-tpt-tpc"></a>

### Complex types and JSON columns on entity types with TPT/TPC inheritance

EF Core has supported complex types and JSON columns for several versions, allowing you to model and persist nested, structured data within your entities. However, until now these features could not be used on entities with TPT (table-per-type) or TPC (table-per-concrete-type) inheritance.

Starting with EF 11, you can now use complex types and JSON columns on entity types with TPT and TPC inheritance mappings. For example, consider the following entity types with a TPT inheritance strategy:

```csharp
public abstract class Animal
{
    public int Id { get; set; }
    public string Name { get; set; }
    public required AnimalDetails Details { get; set; }
}

public class Dog : Animal
{
    public string Breed { get; set; }
}

public class Cat : Animal
{
    public bool IsIndoor { get; set; }
}

[ComplexType]
public class AnimalDetails
{
    public DateTime BirthDate { get; set; }
    public string? Veterinarian { get; set; }
}
```

With the following TPT mapping configuration:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Animal>().UseTptMappingStrategy();
}
```

EF 11 now properly supports this scenario, creating the `Details_BirthDate` and `Details_Veterinarian` columns on the `Animal` table for the complex type properties.

Similarly, JSON columns are now supported with TPT/TPC. The following configuration maps the `Details` property to a JSON column:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Animal>()
        .UseTptMappingStrategy()
        .ComplexProperty(a => a.Details, b => b.ToJson());
}
```

This enhancement removes a significant limitation when modeling complex domain hierarchies, allowing you to combine the flexibility of TPT/TPC inheritance with the power of complex types and JSON columns.

> [!NOTE]
> In EF Core 11.0, querying a TPC hierarchy fails when a complex property mapped to JSON is declared on an abstract base type; map that complex property to columns instead. See [issue #39814](https://github.com/dotnet/efcore/issues/39814).

For more information, see [Complex types with TPT and TPC inheritance](xref:core/modeling/complex-types#complex-types-with-entity-inheritance) and [Inheritance](xref:core/modeling/inheritance).

<a name="complex-types-cosmos"></a>

### Complex types in Azure Cosmos DB

Complex types are now fully supported in the Azure Cosmos DB provider, embedded as nested JSON objects or arrays. For more information, [see the Cosmos DB section below](#cosmos-complex-types) and [Complex types](xref:core/providers/cosmos/modeling#complex-types).

<a name="complex-types-property-chaining"></a>

### Configuring complex type properties via lambda chaining

Previously, configuring a property on a complex type required first calling `ComplexProperty` to get the complex type builder, and then calling `Property` on it:

```csharp
modelBuilder.Entity<MyEntity>()
    .ComplexProperty(e => e.Details)
    .Property(d => d.Description)
    .HasMaxLength(500);
```

EF Core 11 now allows configuring complex type properties directly by chaining member access in the lambda expression passed to `Property`:

```csharp
modelBuilder.Entity<MyEntity>()
    .Property(e => e.Details.Description)
    .HasMaxLength(500);
```

This simplifies model configuration by removing the need to explicitly navigate through intermediate complex type builders to reach the property you want to configure.

<a name="complex-types-keys-indexes"></a>

### Keys and indexes on complex type properties

Keys and indexes can now use scalar properties nested inside non-collection complex types:

```csharp
modelBuilder.Entity<Customer>()
    .HasKey(c => c.CustomerId.Value);

modelBuilder.Entity<Customer>()
    .HasIndex(c => c.Address.PostalCode);
```

The same paths can be configured by name:

```csharp
modelBuilder.Entity<Customer>()
    .HasIndex("Address.PostalCode");
```

For relational providers, indexes can also target paths inside complex types mapped to JSON columns. Complex collection paths use `[]` for all elements or a numeric indexer for a specific element:

```csharp
modelBuilder.Entity<Order>()
    .ComplexCollection(o => o.Items, b => b.ToJson());

modelBuilder.Entity<Order>()
    .HasIndex("Items[].Sku");
```

For more information, see [Keys](xref:core/modeling/keys#keys-on-complex-type-properties) and [Indexes](xref:core/modeling/indexes#indexes-on-complex-type-properties).

<a name="complex-types-stabilization"></a>

### Stabilization and bug fixes

Significant effort has gone into making sure that complex type support is stable and bug-free, to unblock using complex types as an alternative to the owned entity mapping approach. Bugs fixed include:

* [Error querying on complex type whose container is mapped to a table and a view](https://github.com/dotnet/efcore/issues/34706)
* [Problem with ComplexProperty in EF9, when using the TPT approach](https://github.com/dotnet/efcore/issues/35392)
* [Comparison of complex types does not compare properties within nested complex types](https://github.com/dotnet/efcore/issues/37391)
* [Assignment of complex type does not assign nested properties correctly (ExecuteUpdate)](https://github.com/dotnet/efcore/issues/37395)
* [Map two classes with same nullable complex properties to same column → NullReferenceException](https://github.com/dotnet/efcore/issues/37335)
* [Complex property stored as JSON marked non-nullable in TPH class hierarchy](https://github.com/dotnet/efcore/issues/37404)
* [EntityEntry.ReloadAsync throws when nullable complex property is null](https://github.com/dotnet/efcore/issues/37559)
* [Unnecessary columns in SQL with Complex Types + object closures in projections](https://github.com/dotnet/efcore/issues/37551)

## LINQ and SQL translation

<a name="linq-to-one-join-pruning"></a>

### Better SQL for to-one joins

EF Core 11 generates better SQL when querying with to-one (reference) navigation includes in two ways.

First, when using split queries (`AsSplitQuery()`), EF previously added unnecessary joins to reference navigations in the SQL generated for collection queries. For example, consider the following query:

```csharp
var blogs = context.Blogs
    .Include(b => b.BlogType)
    .Include(b => b.Posts)
    .AsSplitQuery()
    .ToList();
```

EF Core previously generated a split query for `Posts` that unnecessarily joined `BlogType`:

```sql
-- Before EF Core 11
SELECT [p].[Id], [p].[BlogId], [p].[Title], [b].[Id], [b0].[Id]
FROM [Blogs] AS [b]
INNER JOIN [BlogType] AS [b0] ON [b].[BlogTypeId] = [b0].[Id]
INNER JOIN [Post] AS [p] ON [b].[Id] = [p].[BlogId]
ORDER BY [b].[Id], [b0].[Id]
```

In EF Core 11, the unneeded join is pruned:

```sql
-- EF Core 11
SELECT [p].[Id], [p].[BlogId], [p].[Title], [b].[Id]
FROM [Blogs] AS [b]
INNER JOIN [Post] AS [p] ON [b].[Id] = [p].[BlogId]
ORDER BY [b].[Id]
```

Second, EF no longer adds redundant keys from reference navigations to `ORDER BY` clauses. Because a reference navigation's key is functionally determined by the parent entity's key (via the foreign key), it does not need to appear separately. For example:

```csharp
var blogs = context.Blogs
    .Include(b => b.Owner)
    .Include(b => b.Posts)
    .ToList();
```

EF Core previously included `[p].[PersonId]` in the `ORDER BY`, even though `[b].[BlogId]` already uniquely identifies the row:

```sql
-- Before EF Core 11
ORDER BY [b].[BlogId], [p].[PersonId]
```

In EF Core 11, the redundant column is omitted:

```sql
-- EF Core 11
ORDER BY [b].[BlogId]
```

Both optimizations can have a significant positive impact on query performance, especially when multiple reference navigations are included. A simple, common split query scenario showed a **29% improvement in querying performance**, as the database no longer has to perform the to-one join; single queries are also significantly improved by the removal of the ORDER BY, even if a bit less: one scenario showed a **22% improvement**.

For more information on split queries, see [Single vs. split queries](xref:core/querying/single-split-queries). More details on the benchmark are available [here](https://github.com/dotnet/efcore/issues/29182#issuecomment-4231140289), and as always, actual performance in your application will vary based on your schema, data and a variety of other factors.

<a name="linq-groupby-enhancements"></a>

### GroupBy enhancements

EF Core 11 improves the translation of `GroupBy` queries:

* Queries can now keep composing after reducing each group to a single row with `First`/`Single`/`Last`, for example by accessing a navigation on the per-group top row:

  ```csharp
  var topOrders = await context.Orders
      .GroupBy(o => o.CustomerId)
      .Select(g => g.OrderByDescending(o => o.Amount).First())
      .Select(o => new { o.Customer.Name, o.Amount })
      .ToListAsync();
  ```

* Aggregates over reference navigations, such as `g.Max(o => o.Customer.Region)`, are translated with a single join before grouping, rather than with a correlated subquery that re-scans the table for every group:

  ```sql
  SELECT [o].[EmployeeId] AS [Key], MAX([c].[Region]) AS [TopRegion]
  FROM [Orders] AS [o]
  INNER JOIN [Customers] AS [c] ON [o].[CustomerId] = [c].[Id]
  GROUP BY [o].[EmployeeId]
  ```

For more information, see [Top row per group](xref:core/querying/complex-query-operators#top-row-per-group).

<a name="linq-subquery-reuse"></a>

### Reuse of single-result subqueries

When a projection reads several members of the same projected `First`/`FirstOrDefault`/`Single`/`Last` result, EF Core 11 now fetches those members through a single join instead of a separate subquery for each member:

```csharp
var customers = await context.Customers
    .Select(c => new { c.Name, FirstOrder = c.Orders.OrderBy(o => o.Id).FirstOrDefault() })
    .Select(x => new { x.Name, x.FirstOrder!.Id, x.FirstOrder.Status })
    .ToListAsync();
```

```sql
SELECT [c].[Name], [o1].[Id], [o1].[Status]
FROM [Customers] AS [c]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Status], [o0].[CustomerId0]
    FROM (
        SELECT [o].[Id], [o].[Status], [o].[CustomerId] AS [CustomerId0], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerId] ORDER BY [o].[Id]) AS [row]
        FROM [Orders] AS [o]
    ) AS [o0]
    WHERE [o0].[row] <= 1
) AS [o1] ON [c].[Id] = [o1].[CustomerId0]
```

<a name="linq-collection-predicates"></a>

### New collection predicate translations

EF Core 11 translates <xref:System.Collections.Generic.List`1.Exists*?displayProperty=nameWithType> to SQL, in the same way as `Any` with a predicate:

```csharp
var blogs = await context.Blogs
    .Where(b => b.Posts.Exists(p => p.Title.Contains("EF")))
    .ToListAsync();
```

In addition, checking whether a `byte[]` property is non-empty with `Any()` is now translated, to `DATALENGTH([b].[Data]) > 0` on SQL Server and `length("b"."Data") > 0` on SQLite.

For more information, see [Collection predicates](xref:core/querying/complex-query-operators#collection-predicates).

<a name="linq-null-sql"></a>

### More compact SQL for null handling

EF Core 11 generates simpler SQL for some common conditional expressions:

* A conditional that returns `null` when a value equals a constant is translated to `NULLIF`. For example, `o.Status == 0 ? null : o.Status` now generates `NULLIF([o].[Status], 0)` instead of a `CASE` expression.
* A conditional that only replicates SQL's native null propagation, such as `o.Date != null ? o.Date : null`, is now simplified to just `[o].[Date]`.

<a name="linq-fulljoin"></a>

### Support for the new .NET 11 `FullJoin` operator

.NET 11 adds the <xref:System.Linq.Queryable.FullJoin*?displayProperty=nameWithType> LINQ operator, which keeps rows from both input collections and matches them when keys are equal. EF Core 11 translates this operator to `FULL JOIN` on relational databases:

```csharp
var results = await context.Customers
    .FullJoin(
        context.Orders,
        c => c.Id,
        o => o.CustomerId,
        (c, o) => new { Customer = c, Order = o })
    .ToListAsync();
```

This generates SQL similar to the following:

```sql
SELECT [c].[Id], [c].[Name], [o].[Id], [o].[CustomerId], [o].[OrderDate]
FROM [Customers] AS [c]
FULL JOIN [Orders] AS [o] ON [c].[Id] = [o].[CustomerId]
```

Either side of a result row can be `null` when it has no match on the other side. For more information, see [Full join](xref:core/querying/complex-query-operators#full-join).

<a name="linq-strip-noop-casts"></a>

### Stripping of no-op CASTs

EF Core sometimes generated SQL `CAST` expressions that converted a column to the type it already stores — for example, `CAST([u].[Name] AS nvarchar(max))` on a column that is already `nvarchar(max)`. This commonly occurred with [value-converted](xref:core/modeling/value-conversions) properties whose CLR type has an implicit conversion to the provider type, but could also happen in other scenarios. Such redundant casts produce unnecessary work and can prevent the database from using indexes on the column.

EF Core 11 now detects and strips these no-op `CAST` expressions during SQL post-processing. For example, the following query:

```sql
SELECT [u].[Id], [u].[Name]
FROM [Users] AS [u]
WHERE CAST([u].[Name] AS nvarchar(max)) LIKE N'Name%'
```

Now generates cleaner SQL:

```sql
SELECT [u].[Id], [u].[Name]
FROM [Users] AS [u]
WHERE [u].[Name] LIKE N'Name%'
```

This allows the database to use any index defined on the column, which can significantly improve query performance.

<a name="linq-maxby-minby"></a>

### MaxBy and MinBy

EF Core now supports translating the LINQ <xref:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MaxByAsync*> and <xref:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MinByAsync*> methods (and their sync counterparts). These methods allow you to find the element with the maximum or minimum value for a given key selector, rather than just the maximum or minimum value itself.

For example, to find the blog with the most posts:

```csharp
var blogWithMostPosts = await context.Blogs.MaxByAsync(b => b.Posts.Count());
```

This translates to the following SQL:

```sql
SELECT TOP(1) [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
ORDER BY (
    SELECT COUNT(*)
    FROM [Posts] AS [p]
    WHERE [b].[Id] = [p].[BlogId]) DESC
```

Similarly, `MinByAsync` orders ascending and returns the element with the minimum value for the key selector. For more information, see [Complex query operators](xref:core/querying/complex-query-operators).

### EF.Functions.JsonPathExists()

EF Core 11 introduces <xref:Microsoft.EntityFrameworkCore.RelationalDbFunctionsExtensions.JsonPathExists*?displayProperty=nameWithType>, which checks whether a given JSON path exists in a JSON document. On SQL Server, this translates to the [`JSON_PATH_EXISTS`](/sql/t-sql/functions/json-path-exists-transact-sql) function (available since SQL Server 2022).

The following query filters blogs to those whose JSON data contains an `OptionalInt` property:

```csharp
var blogs = await context.Blogs
    .Where(b => EF.Functions.JsonPathExists(b.JsonData, "$.OptionalInt"))
    .ToListAsync();
```

This generates the following SQL:

```sql
SELECT [b].[Id], [b].[Name], [b].[JsonData]
FROM [Blogs] AS [b]
WHERE JSON_PATH_EXISTS([b].[JsonData], N'$.OptionalInt') = 1
```

`EF.Functions.JsonPathExists()` accepts a JSON value and a JSON path to check for. It can be used with scalar string properties, complex types, and owned entity types mapped to JSON columns.

For the full `JSON_PATH_EXISTS` SQL Server documentation, see [`JSON_PATH_EXISTS`](/sql/t-sql/functions/json-path-exists-transact-sql).

## SQL Server

<a name="sqlserver-vector-search"></a>

### VECTOR_SEARCH() and vector indexes

> [!WARNING]
> `VECTOR_SEARCH()` and vector indexes are currently preview features in SQL Server, and not all SQL Server editions and versions support them; see the [SQL Server documentation](/sql/t-sql/functions/vector-search-transact-sql). The EF Core APIs for these features are experimental and produce the `EF9105` diagnostic, which you must suppress to use them (for example, with `<NoWarn>$(NoWarn);EF9105</NoWarn>` in your project file).

In EF Core 10, we introduced translation for `EF.Functions.VectorDistance()`, which is a scalar function that computes the distance between two vectors. This function can be used in LINQ queries for vector similarity search, allowing you to find the most similar embeddings to a given embedding. However, `VectorDistance()` computes an _exact_ distance between the given vectors.

When querying large datasets, SQL Server 2025 also supports performing _approximate_ search over a [vector index](/sql/t-sql/statements/create-vector-index-transact-sql), which provides much better performance at the expense of returning items that are approximately similar - rather than exactly similar - to the query. EF 11 now supports creating vector indexes through migrations with <xref:Microsoft.EntityFrameworkCore.SqlServerEntityTypeBuilderExtensions.HasVectorIndex*>; the distance metric is required and is specified with <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.SqlServerVectorIndexBuilder`1.HasMetric*>:

[!code-csharp[VectorIndex](../../../../samples/core/SqlServer/VectorSearch/VectorSearchContext.cs?name=VectorIndex)]

Once you have a vector index, you can use the <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.VectorSearch*> extension method on your `DbSet`, and chain `Take()` and <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.WithApproximate*> to perform an approximate search:

[!code-csharp[VectorSearch](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=VectorSearch)]

This translates to the SQL Server [`VECTOR_SEARCH()`](/sql/t-sql/functions/vector-search-transact-sql) table-valued function. `Take()` specifies the number of results to return, and `WithApproximate()` instructs SQL Server to use the vector index for approximate nearest neighbor (ANN) search, adding `WITH APPROXIMATE` to the SQL `TOP` clause. Without `WithApproximate()`, an exact k-nearest neighbor (kNN) search is performed instead.

`VectorSearch()` returns <xref:Microsoft.EntityFrameworkCore.VectorSearchResult`1>, allowing you to access the distance alongside the entity.

For more information, see the [full documentation on vector search](xref:core/providers/sql-server/vector-search).

<a name="sqlserver-vector-not-auto-loaded"></a>

### Vector properties not loaded by default

EF Core 11 changes how vector properties are loaded: `SqlVector<T>` columns are no longer included in `SELECT` statements when materializing entities. Since vectors can be quite large—containing hundreds or thousands of floating-point numbers—this avoids unnecessary data transfer in the common case where vectors are ingested and used for search but not read back.

```csharp
// Vector column is excluded from the projected entity
var blogs = await context.Blogs.OrderBy(b => b.Name).ToListAsync();
// Generates: SELECT [b].[Id], [b].[Name] FROM [Blogs] AS [b] ...

// Explicit projection still loads the vector
var embeddings = await context.Blogs
    .Select(b => new { b.Id, b.Embedding })
    .ToListAsync();
```

Vector properties can still be used in `WHERE` and `ORDER BY` clauses—including with `VectorDistance()` and `VectorSearch()`—and EF will correctly include them in the SQL, just not in the entity projection. To load a specific vector property with its entity, set <xref:Microsoft.EntityFrameworkCore.Metadata.IMutableProperty.IsAutoLoaded> to `true`; see [Loading vector properties](xref:core/providers/sql-server/vector-search#loading-vector-properties).

This optimization can have a dramatic impact on application speed: a minimal benchmark showed an almost 9x (that's nine-fold) increase in performance, and that's while running against a local database. The optimization is even more impactful as latency to the database grows: when executing against a remote Azure SQL database, an improvement of around 22x was observed. More details on the benchmark are available [here](https://github.com/dotnet/efcore/issues/37279#issuecomment-4232243062), and as always, actual performance in your application will vary based on your entity, vector properties and latency.

<a name="sqlserver-full-text"></a>

### Full-text search improvements

#### Full-text search catalog and index creation

SQL Server's [full-text search](/sql/relational-databases/search/full-text-search) requires a full-text catalog and index to be set up on your database before you can use it. EF 11 now allows configuring full-text catalogs and indexes in your model, so that [EF migrations](xref:core/managing-schemas/migrations/index) can automatically create and manage them for you:

```csharp
// In your OnModelCreating:
modelBuilder.HasFullTextCatalog("ftCatalog");

modelBuilder.Entity<Blog>()
    .HasFullTextIndex(b => b.FullName)
    .UseKeyIndex("PK_Blogs")
    .UseCatalog("ftCatalog");
```

This generates the following SQL in a migration:

```sql
CREATE FULLTEXT CATALOG [ftCatalog];
CREATE FULLTEXT INDEX ON [Blogs]([FullName]) KEY INDEX [PK_Blogs] ON [ftCatalog];
```

Previously, full-text catalog and index creation had to be managed manually by adding SQL to migrations. For full details on setting up full-text catalogs and indexes, see the [full-text search documentation](xref:core/providers/sql-server/full-text-search#setting-up-full-text-search).

<a name="sqlserver-full-text-tvf"></a>

#### Full-text search table-valued functions

EF Core has long provided support for SQL Server's full-text search predicates `FREETEXT()` and `CONTAINS()`, via `EF.Functions.FreeText()` and `EF.Functions.Contains()`. These predicates can be used in LINQ `Where()` clauses to filter results based on search criteria.

However, SQL Server also has table-valued function versions of these functions, [`FREETEXTTABLE()`](/sql/relational-databases/system-functions/freetexttable-transact-sql) and [`CONTAINSTABLE()`](/sql/relational-databases/system-functions/containstable-transact-sql), which also return a ranking score along with the results, providing additional flexibility over the predicate versions. EF 11 now supports these table-valued functions via <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.FreeTextTable*> and <xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.ContainsTable*>. Both return <xref:Microsoft.EntityFrameworkCore.Query.FullTextSearchResult`1>, which contains the key of each matching row and its rank; to get the entities, join the results back to the table on the key:

[!code-csharp[FreeTextTable](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=FreeTextTable)]

This allows for more sophisticated result ordering and filtering based on relevance scores.

For more information, see the [full documentation on full-text search](xref:core/providers/sql-server/full-text-search).

<a name="sqlserver-hybrid-search"></a>

#### Hybrid search

SQL Server vector search can be combined with full-text table-valued functions to implement _hybrid search_: full-text search finds exact linguistic matches, vector search finds semantically similar results, and the two rankings are merged. With EF Core 11, both searches can be expressed in LINQ and their top results combined - for example with reciprocal rank fusion (RRF), which scores each row by its position in each result list:

[!code-csharp[HybridSearch](../../../../samples/core/SqlServer/VectorSearch/VectorSearchSample.cs?name=HybridSearch)]

For more information, see the [SQL Server vector search documentation](xref:core/providers/sql-server/vector-search#hybrid-search).

<a name="sql-server-json-contains"></a>

### Contains operations using JSON_CONTAINS

SQL Server 2025 introduced the [`JSON_CONTAINS`](/sql/t-sql/functions/json-contains-transact-sql) function, which checks whether a value exists in a JSON document. Starting with EF Core 11, when targeting SQL Server 2025, LINQ `Contains` queries over primitive (or scalar) collections stored as JSON are translated to use this function, replacing the previous, less efficient `OPENJSON`-based translation.

The following query checks whether a blog's `Tags` collection contains a specific tag:

```csharp
var blogs = await context.Blogs
    .Where(b => b.Tags.Contains("ef-core"))
    .ToListAsync();
```

Before EF 11 - or when targeting older SQL Server versions - this generates the following SQL:

```sql
SELECT [b].[Id], [b].[Name], [b].[Tags]
FROM [Blogs] AS [b]
WHERE N'ef-core' IN (
    SELECT [t].[value]
    FROM OPENJSON([b].[Tags]) WITH ([value] nvarchar(max) '$') AS [t]
)
```

With EF 11, configure EF to target SQL Server 2025 by setting the compatibility level as follows:

```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .UseSqlServer("<CONNECTION STRING>", o => o.UseCompatibilityLevel(170));
```

At that point, EF will instead generate the following SQL:

```sql
SELECT [b].[Id], [b].[Name], [b].[Tags]
FROM [Blogs] AS [b]
WHERE JSON_CONTAINS([b].[Tags], 'ef-core') = 1
```

`JSON_CONTAINS()` can notably make use of a [JSON index](/sql/t-sql/statements/create-json-index-transact-sql), if one is defined.

> [!NOTE]
> `JSON_CONTAINS` does not support searching for null values. As a result, this translation is only applied when EF can determine that at least one side is non-nullable — either the item being searched for (e.g. a non-null constant or a non-nullable column), or the collection's elements. When this cannot be determined, EF falls back to the previous `OPENJSON`-based translation.

#### EF.Functions.JsonContains()

In the section above, EF Core automatically translates LINQ `Contains` queries over primitive collections to use the SQL Server `JSON_CONTAINS` function. In some cases, however, you may want to directly invoke `JSON_CONTAINS` yourself, for example to search for a value at a specific path, or to specify a search mode. For these cases, EF Core 11 introduces <xref:Microsoft.EntityFrameworkCore.SqlServerDbFunctionsExtensions.JsonContains*?displayProperty=nameWithType>.

> [!NOTE]
> `EF.Functions.JsonContains()` is experimental and produces the `EF9106` diagnostic, which you must suppress to use it (for example, with `#pragma warning disable EF9106`).

The following query checks whether a blog's JSON data contains a specific value at a given path:

```csharp
var blogs = await context.Blogs
    .Where(b => EF.Functions.JsonContains(b.JsonData, 8, "$.Rating") == 1)
    .ToListAsync();
```

This generates the following SQL:

```sql
SELECT [b].[Id], [b].[Name], [b].[JsonData]
FROM [Blogs] AS [b]
WHERE JSON_CONTAINS([b].[JsonData], 8, N'$.Rating') = 1
```

`EF.Functions.JsonContains()` accepts the JSON value to search in, the value to search for, and optionally a JSON path and a search mode. It can be used with scalar string properties, complex types, and owned entity types mapped to JSON columns.

For the full `JSON_CONTAINS` SQL Server documentation, see [`JSON_CONTAINS`](/sql/t-sql/functions/json-contains-transact-sql).

<a name="sqlserver-json-indexes"></a>

### JSON indexes

EF Core 11 can create and scaffold [SQL Server JSON indexes](/sql/t-sql/statements/create-json-index-transact-sql) for paths inside complex types mapped to JSON columns:

```csharp
modelBuilder.Entity<Customer>()
    .ComplexProperty(c => c.Contact, b => b.ToJson().HasColumnType("json"));

modelBuilder.Entity<Customer>()
    .HasIndex("Contact.Address.City");
```

This generates SQL similar to:

```sql
CREATE JSON INDEX [IX_Customers_Contact_Address_City]
ON [Customers]([Contact]) FOR (N'$.Address.City');
```

For more information, see [JSON indexes](xref:core/providers/sql-server/index#json-indexes).

<a name="sqlserver-temporal-clr-properties"></a>

### Temporal period properties mapped to CLR properties

Previously, the period properties (`PeriodStart`/`PeriodEnd`) on temporal tables were required to be [shadow properties](xref:core/modeling/shadow-properties), meaning they existed only in the EF model and not as CLR properties on your .NET entity types. Starting with EF Core 11, period properties can now be mapped to regular CLR properties on the entity type, making it easier to access their values directly without using `EF.Property`.

To map period columns to CLR properties, add `DateTime` properties to your entity type and configure them with the lambda-based `HasPeriodStart`/`HasPeriodEnd` overloads:

```csharp
public class Employee
{
    public Guid EmployeeId { get; set; }
    public string Name { get; set; }
    public string Position { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}

modelBuilder
    .Entity<Employee>()
    .ToTable(
        "Employees",
        b => b.IsTemporal(
            b =>
            {
                b.HasPeriodStart(e => e.PeriodStart);
                b.HasPeriodEnd(e => e.PeriodEnd);
            }));
```

Once period properties are mapped to CLR properties, you can reference them directly in LINQ queries — for example, in `OrderBy`, `Select`, or `Where` clauses — without needing `EF.Property`:

```csharp
var history = context.Employees
    .TemporalAll()
    .OrderBy(e => e.PeriodStart)
    .Select(e => new { e.Name, e.PeriodStart, e.PeriodEnd })
    .ToList();
```

Period properties remain configured with `ValueGenerated.OnAddOrUpdate`, so their values are always generated by SQL Server and excluded from INSERT and UPDATE statements.

For more information, see the [full documentation on temporal tables](xref:core/providers/sql-server/temporal-tables#mapping-period-columns-to-clr-properties).

<a name="sqlserver-temporal-visible-periods"></a>

### Visible temporal period columns

By default, EF creates temporal period columns as `HIDDEN`, so they aren't returned by `SELECT *`. Starting with EF Core 11, a period column can be made visible by calling <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.TemporalPeriodPropertyBuilder.IsHidden*> with `false`:

```csharp
modelBuilder.Entity<Employee>()
    .ToTable("Employees", tb => tb.IsTemporal(ttb =>
    {
        ttb.HasPeriodStart(e => e.PeriodStart).IsHidden(false);
        ttb.HasPeriodEnd(e => e.PeriodEnd).IsHidden(false);
    }));
```

For more information, see [Making period columns visible](xref:core/providers/sql-server/temporal-tables#making-period-columns-visible).

<a name="sqlserver-parse"></a>

### Translation of Parse methods

EF Core 11 translates the single-argument `Parse(string)` methods of <xref:System.Boolean>, <xref:System.Byte>, <xref:System.Int16>, <xref:System.Int32>, <xref:System.Int64>, <xref:System.Decimal>, <xref:System.Double>, and <xref:System.Single> to SQL Server `CAST` expressions:

```csharp
var orders = await context.Orders
    .Where(o => int.Parse(o.Code) > 5)
    .ToListAsync();
```

```sql
SELECT [o].[Id], [o].[Code]
FROM [Orders] AS [o]
WHERE CAST([o].[Code] AS int) > 5
```

Unlike in .NET, parsing is performed by SQL Server: invalid input causes a SQL Server conversion error, and culture-specific formats aren't supported. For more information, see the [SQL Server function mappings](xref:core/providers/sql-server/functions).

<a name="sqlserver-datetimeoffset-translations"></a>

### Additional DateTimeOffset and date/time translations

EF Core 11 adds several new SQL Server translations for `DateTimeOffset`. Properties such as `DateTime`, `UtcDateTime`, and `LocalDateTime` are now translated, allowing you to access the `DateTime` component directly in your queries: `DateTime` returns the date and time component without converting the offset, while `UtcDateTime` and `LocalDateTime` represent UTC and server-local conversions, respectively. `Offset.TotalMinutes` is also translated, giving access to the offset component, and `ToOffset(offset)` allows converting a `DateTimeOffset` to a different offset via SQL Server's `SWITCHOFFSET`.

You can also now construct a `DateTimeOffset` from a `DateTime` directly in LINQ queries, using `new DateTimeOffset(dateTime)` or `new DateTimeOffset(dateTime, offset)`, which translates to SQL Server's `TODATETIMEOFFSET` function.

In addition, `EF.Functions.DateTrunc()` is now available for truncating `DateTime`, `DateTimeOffset`, `DateOnly` and `TimeOnly` values to a specified precision (e.g. day, hour, minute), translating to SQL Server's [`DATETRUNC`](/sql/t-sql/functions/datetrunc-transact-sql) function.

For the complete list of date/time function translations, see the [SQL Server function mappings page](xref:core/providers/sql-server/functions).

### Other changes

* <xref:Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions.UseSqlServer*> now defaults to compatibility level 160 (SQL Server 2022), enabling SQL Server 2022-specific translations such as `LEAST` and `GREATEST` by default; see the [breaking change note](xref:core/what-is-new/ef-core-11.0/breaking-changes#sqlserver-compatibility-level-160) for more information.

## SQLite

<a name="sqlite-ordered-string-aggregation"></a>

### Ordering in string aggregation

EF Core can translate `string.Join` and `string.Concat` over a grouping to SQLite's `group_concat` aggregate function. Starting with EF 11, these translations also support ordering the aggregated values, by applying `OrderBy`/`OrderByDescending` inside the aggregate. Previously, queries that ordered the values fell back to client evaluation.

For example, the following query concatenates each blog's post titles, ordered by descending post `Id`:

```csharp
var blogs = await context.Blogs
    .Select(b => new
    {
        b.Name,
        Posts = string.Join(
            ", ",
            b.Posts.OrderByDescending(p => p.Id).Select(p => p.Title))
    })
    .ToListAsync();
```

This translates to the following SQL, which uses `group_concat` with an `ORDER BY` clause:

```sql
SELECT "b"."Name", COALESCE(group_concat("p"."Title", ', ' ORDER BY "p"."Id" DESC), '') AS "Posts"
FROM "Blogs" AS "b"
LEFT JOIN "Posts" AS "p" ON "b"."Id" = "p"."BlogId"
GROUP BY "b"."Id", "b"."Name"
```

Ordering inside `group_concat` requires SQLite 3.44.0 or later.

<a name="sqlite-uint128"></a>

### UInt128 support

`Microsoft.Data.Sqlite` can now bind <xref:System.UInt128> parameter values. The value is stored as a zero-padded, 39-digit text representation, which preserves correct ordering and comparison of values directly in the database.

> [!NOTE]
> Reading <xref:System.UInt128> values from data readers is not yet supported.

<a name="sqlite-half"></a>

### Half support

EF Core and `Microsoft.Data.Sqlite` now support <xref:System.Half> values, which are stored as `REAL`. `Half` properties can be mapped directly or used inside complex types mapped to JSON, and `Microsoft.Data.Sqlite` can bind `Half` parameters and read them with <xref:System.Data.Common.DbDataReader.GetFieldValue*>. For more information, see [Half-precision floating-point values](xref:core/providers/sqlite/index#half-precision-floating-point-values).

<a name="sqlite-timeonly-members"></a>

### TimeOnly component translations

The <xref:System.TimeOnly.Hour?displayProperty=nameWithType>, <xref:System.TimeOnly.Minute?displayProperty=nameWithType>, and <xref:System.TimeOnly.Second?displayProperty=nameWithType> properties are now translated on SQLite:

[!code-csharp[TimeOnlyComponents](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=TimeOnlyComponents)]

Each component is translated with `strftime`; for example, `r.RecordedAt.Hour` becomes `CAST(strftime('%H', "r"."RecordedAt") AS INTEGER)`.

For the complete list of translations, see the [SQLite function mappings](xref:core/providers/sqlite/functions).

## Cosmos DB

<a name="cosmos-complex-types"></a>

### Complex types

EF Core [complex types](xref:core/what-is-new/ef-core-10.0/whatsnew#complex-types) are now fully supported in the Azure Cosmos DB provider; they are embedded as nested JSON objects (or arrays, for collections) within the owning document, with support for queries, inserts, and updates.

For example, the following configures `ShippingAddress` as a complex type:

#### [Fluent API](#tab/fluent-api)

```csharp
modelBuilder.Entity<Order>()
    .ComplexProperty(o => o.ShippingAddress);
```

#### [Data Annotations](#tab/data-annotations)

```csharp
[ComplexType]
public class ShippingAddress
{
    public required string Street { get; set; }
    public required string City { get; set; }
}
```

***

Complex types are generally a better fit than owned types when mapping to JSON documents: unlike owned types, complex types have value semantics and no identity, which means they work better in scenarios such as comparing two embedded objects within the same document.

This feature was contributed by [@JoasE](https://github.com/JoasE) - many thanks!

<a name="cosmos-indexes"></a>

### Indexes and indexing policy

EF Core 11 adds support for more Azure Cosmos DB indexing policy configuration. You can now disable automatic indexing, exclude individual paths when automatic indexing is enabled, and emit explicit single-property, composite, vector, and full-text indexes:

```csharp
modelBuilder.Entity<Order>(b =>
{
    b.HasAutomaticIndexing()
        .Except("/InternalNotes/?");

    b.HasIndex(o => new { o.CustomerId, o.OrderDate });
});
```

Indexes can also traverse complex type properties and complex collections:

```csharp
modelBuilder.Entity<Order>()
    .HasIndex(o => o.Items.Select(i => i.Sku));
```

For more information, see [Indexing policy](xref:core/providers/cosmos/modeling#indexing-policy).

<a name="cosmos-transactional-batches"></a>

### Transactional batches

Azure Cosmos DB supports [transactional batches](/azure/cosmos-db/transactional-batch), which allow multiple operations to be executed atomically and in a single roundtrip against a single partition. Starting with EF Core 11, the provider leverages transactional batches by default, providing best-effort atomicity and improved performance when saving changes.

The batching behavior can be controlled via the <xref:Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.AutoTransactionBehavior?displayProperty=nameWithType> property:

* **Auto** (default): Operations are grouped into transactional batches by container and partition. Batches are executed sequentially; if a batch fails, subsequent batches are not executed.
* **Never**: Transactional batches aren't used, and each operation is performed individually. Unless [bulk execution](#cosmos-bulk-execution) is allowed, operations are executed sequentially (the pre-11 behavior).
* **Always**: Requires all operations to fit in a single transactional batch; throws if they cannot.

For more information, [see the documentation](xref:core/providers/cosmos/saving#transactionality-and-transactional-batches).

This feature was contributed by [@JoasE](https://github.com/JoasE) - many thanks!

<a name="cosmos-bulk-execution"></a>

### Bulk execution

Azure Cosmos DB supports _bulk execution_, which allows multiple document operations to be executed in parallel and across DbContext instances, significantly improving throughput when saving many entities at once. EF Core now supports bulk execution via the <xref:Microsoft.EntityFrameworkCore.Infrastructure.CosmosDbContextOptionsBuilder.BulkExecutionAllowed*> option. Since transactional batches can't be executed in bulk, also set `AutoTransactionBehavior` to `Never` for the operations that should use bulk execution:

```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.UseCosmos(
        "<connection string>",
        databaseName: "OrdersDB",
        options => options.BulkExecutionAllowed());
```

```csharp
context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;
await context.SaveChangesAsync();
```

If bulk execution is allowed but `AutoTransactionBehavior` isn't `Never`, `SaveChangesAsync` throws by default, since the <xref:Microsoft.EntityFrameworkCore.Diagnostics.CosmosEventId.BulkExecutionWithTransactionalBatch?displayProperty=nameWithType> warning is configured as an error.

For more information, [see the documentation](xref:core/providers/cosmos/saving#bulk-execution).

This feature was contributed by [@JoasE](https://github.com/JoasE) - many thanks!

<a name="cosmos-session-tokens"></a>

### Session token management

Azure Cosmos DB uses session tokens to track read-your-writes consistency within a session. When running in an environment with multiple instances (e.g., with round-robin load balancing), you may need to manually manage session tokens to ensure consistency across requests.

EF Core now provides APIs to retrieve and set session tokens on a `DbContext`. To enable manual session token management, configure the <xref:Microsoft.EntityFrameworkCore.Infrastructure.CosmosDbContextOptionsBuilder.SessionTokenManagementMode*>:

```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.UseCosmos(
        "<connection string>",
        databaseName: "OrdersDB",
        options => options.SessionTokenManagementMode(SessionTokenManagementMode.SemiAutomatic));
```

You can then retrieve and use session tokens:

```csharp
// After performing operations, retrieve the session token
var sessionToken = context.Database.GetSessionToken();

// Later, in a different context instance, apply the session token before reading
context.Database.UseSessionToken(sessionToken);
var result = await context.Documents.FindAsync(id);
```

For more information, [see the documentation](xref:core/providers/cosmos/saving#session-token-management).

This feature was contributed by [@JoasE](https://github.com/JoasE) - many thanks!

<a name="cosmos-modernized-json-serializer"></a>

### Modernized JSON serializer

EF Core 11 modernizes the Azure Cosmos DB provider's document serialization and deserialization to use `System.Text.Json` (`Utf8JsonReader`/`Utf8JsonWriter`) internally, replacing the previous `Newtonsoft.Json`-based approach. This improves performance and removes the dependency on `Newtonsoft.Json`.

As part of this change, the `__jObject` shadow property (of type `JObject`) that was previously added to every entity type has been removed, and unmapped JSON properties in documents are no longer preserved on round-trip.

> [!IMPORTANT]
> These are breaking changes. See the [breaking changes documentation](xref:core/what-is-new/ef-core-11.0/breaking-changes#cosmos-jObject-removed) and [Cosmos: Unmapped properties are no longer preserved](xref:core/what-is-new/ef-core-11.0/breaking-changes#cosmos-unmapped-properties) for details and mitigations.

<a name="cosmos-undefined-projection"></a>

### Consistent behavior for undefined values in projections

Previously, when projecting scalar properties via optional navigations where a document path was absent (resulting in an `undefined` value in Cosmos DB), behavior was inconsistent: single-property anonymous type projections silently dropped those results, while multi-property projections threw a cryptic exception.

EF Core 11 now consistently throws an `InvalidOperationException` when any part of a projection evaluates to `undefined`. Use <xref:Microsoft.EntityFrameworkCore.CosmosDbFunctionsExtensions.IsDefined*> to filter or <xref:Microsoft.EntityFrameworkCore.CosmosDbFunctionsExtensions.CoalesceUndefined*> to provide fallbacks:

```csharp
var results = await context.Entities
    .Where(x => EF.Functions.IsDefined(x.Associate!.NestedAssociate!.Id))
    .Select(x => new { x.Associate!.NestedAssociate!.Id })
    .ToListAsync();
```

For more information, see the [breaking changes documentation](xref:core/what-is-new/ef-core-11.0/breaking-changes#cosmos-undefined-projection).

This feature was contributed by [@JoasE](https://github.com/JoasE) - many thanks!

<a name="cosmos-casts"></a>

### Casts and conversions

EF Core 11 translates numeric casts and string concatenation with non-string values in Azure Cosmos DB queries. Since Azure Cosmos DB doesn't distinguish between integer and floating-point numbers, numeric casts are translated by removing them, and non-string values concatenated to strings are converted with the `ToString` function:

[!code-csharp[StringConcatenation](../../../../samples/core/Cosmos/Querying/CastsSample.cs?name=StringConcatenation)]

> [!WARNING]
> Since numeric casts are removed, narrowing casts such as `(int)p.Price` don't truncate values on the server. Use `Math.Floor` or `Math.Truncate` when you need to discard the fractional part.

For more information, see [Casts and conversions](xref:core/providers/cosmos/querying#casts-and-conversions).

<a name="cosmos-retries"></a>

### Retries on transient failures

The Azure Cosmos DB provider's execution strategy now also retries queries whose pages fail with a transient error while being iterated, as well as failed transactional batches. Retrying doesn't make multiple batches atomic: a transient failure after some batches of a `SaveChangesAsync` call have already been committed can cause those batches to be executed again. For more information, see [Retries on transient failures](xref:core/providers/cosmos/saving#retries-on-transient-failures).

## Migrations

<a name="migrations-exclude-fk"></a>

### Excluding foreign key constraints from migrations

It is now possible to configure a foreign key relationship in the EF model while preventing the corresponding database constraint from being created by migrations. This is useful for legacy databases without existing constraints, or in data synchronization scenarios where referential integrity constraints might conflict with the synchronization order:

```csharp
modelBuilder.Entity<Blog>()
    .HasMany(e => e.Posts)
    .WithOne(e => e.Blog)
    .HasForeignKey(e => e.BlogId)
    .ExcludeForeignKeyFromMigrations();
```

The relationship is fully supported in EF for queries, change tracking, etc. Only the foreign key constraint in the database is suppressed; a database index is still created on the foreign key column.

Excluding the constraint only affects the database schema; queries still assume that the principal of a required relationship exists. For more information, see [Excluding foreign key constraints from migrations](xref:core/modeling/relationships/foreign-and-principal-keys#excluding-foreign-key-constraints-from-migrations).

<a name="unconstrained-relationships"></a>

### Unconstrained relationships

When the database can contain dependents whose principal doesn't exist - for example, when data comes from an external system - configure the relationship with <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.ReferenceCollectionBuilder.IsConstrained*> set to `false`:

```csharp
modelBuilder.Entity<Post>()
    .HasOne(p => p.Blog)
    .WithMany(b => b.Posts)
    .IsConstrained(false);
```

In addition to not creating a foreign key constraint in the database, EF then treats the principal as possibly missing in queries, even for required relationships: navigating from a post to its blog uses a `LEFT JOIN`, so posts whose blog doesn't exist are still returned, with a `null` blog. The Azure Cosmos DB provider configures relationships as unconstrained by default.

For more information, see [Unconstrained relationships](xref:core/modeling/relationships/foreign-and-principal-keys#unconstrained-relationships).

<a name="migrations-snapshot-latest-id"></a>

### Latest migration ID recorded in model snapshot

When working in team environments, it's common for multiple developers to create migrations on separate branches. When these branches are merged, the migration trees can diverge, leading to issues that are sometimes difficult to detect.

Starting with EF Core 11, the model snapshot now records the ID of the latest migration in <xref:Microsoft.EntityFrameworkCore.Infrastructure.ModelSnapshot.LastMigrationId>. When two developers create migrations on divergent branches, both branches will modify this value in the model snapshot, causing a source control merge conflict. This conflict alerts the team that they need to resolve the divergence - typically by discarding one of the migration trees and creating a new, unified migration.

For more information on managing migrations in team environments, see [Migrations in Team Environments](xref:core/managing-schemas/migrations/teams).

<a name="migrations-add-and-apply"></a>

### Create and apply migrations in one step

The `dotnet ef database update` command now supports creating and applying a migration in a single step using the new `--add` option. This uses Roslyn to compile the migration at runtime, enabling scenarios like .NET Aspire and containerized applications where recompilation isn't possible:

```dotnetcli
dotnet ef database update InitialCreate --add
```

This command scaffolds a new migration named `InitialCreate`, compiles it using Roslyn, and immediately applies it to the database. The migration files are still saved to disk for source control and future recompilation. The same options available for `dotnet ef migrations add` can be used:

```dotnetcli
dotnet ef database update AddProducts --add --output-dir Migrations/Products --namespace MyApp.Migrations
```

In PowerShell, use the `-Add` parameter:

```powershell
Update-Database -Migration InitialCreate -Add
```

For more information, see [Create and apply a migration in one step](xref:core/managing-schemas/migrations/managing#create-and-apply-a-migration-in-one-step).

<a name="migrations-file-scoped-namespaces"></a>

### File-scoped namespaces in generated migrations

Migrations and model snapshots generated by EF Core 11 use file-scoped namespaces, and migration class names now include the migration ID (see the [breaking change note](xref:core/what-is-new/ef-core-11.0/breaking-changes#migration-class-names)). Existing migrations aren't changed. For an example, see [Adding a migration](xref:core/managing-schemas/migrations/managing#add-a-migration).

<a name="migrations-old-snapshot-warning"></a>

### Warning for snapshots created by older EF versions

Improvements in snapshot generation can make the model appear to have pending changes after upgrading EF, even if the model wasn't changed. Starting with EF Core 11, when `Migrate` detects pending model changes and the model snapshot was created with an older major version of EF Core, it logs <xref:Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.OldMigrationVersionWarning> instead of throwing for `PendingModelChangesWarning`. Add a new migration after upgrading to regenerate the snapshot; real model changes that weren't captured in a migration aren't applied. For more information, see [Snapshots created by an older version of EF Core](xref:core/managing-schemas/migrations/managing#snapshots-created-by-an-older-version-of-ef-core).

<a name="migrations-drop-existing"></a>

### Index changes use DROP_EXISTING on SQL Server

When an index definition changes, SQL Server migrations now rebuild the index in a single statement using `DROP_EXISTING`, instead of dropping and recreating it:

```sql
CREATE INDEX [IX_Item] ON [Item] ([Name], [Category]) WITH (DROP_EXISTING = ON);
```

EF falls back to `DROP INDEX` and `CREATE INDEX` when other operations, such as altering an indexed column, must run between dropping and recreating the index. For more information, see [Changing an index](xref:core/providers/sql-server/indexes#changing-an-index).

<a name="migrations-other"></a>

### Other migrations improvements

* Migrations no longer emit `ALTER COLUMN` for a computed column when only its CLR type changes and its SQL expression is unchanged; previously this caused a SQL Server error.
* When a TPC hierarchy switches between per-table sequences and a shared hierarchy sequence, the generated migration now updates the column defaults before dropping the old sequence.
* `dotnet ef migrations bundle` now works in solutions that use [Central Package Management](/nuget/consume-packages/central-package-management).
* `dotnet ef` now honors the startup project's `ProjectDepsFileName` and `ProjectRuntimeConfigFileName` MSBuild properties.

<a name="migrations-remove-connection-offline"></a>

### Connection and offline options for migrations remove

The `dotnet ef migrations remove` and `database drop` commands now accept `--connection` parameters, allowing you to specify the database connection string directly without needing to configure a default connection in your `DbContext`. Additionally, `migrations remove` supports the new `--offline` option to remove a migration without connecting to the database:

```console
# Remove migration with specific connection
dotnet ef migrations remove --connection "Server=prod;Database=MyDb;..."

# Remove migration without connecting to database (offline mode)
dotnet ef migrations remove --offline

# Revert and remove applied migration
dotnet ef migrations remove --force

# Drop specific database by connection string
dotnet ef database drop --connection "Server=test;Database=MyDb;..." --force
```

The `--offline` option skips the database connection check entirely, which is useful when the database is inaccessible or when you're certain the migration hasn't been applied. Note that `--offline` and `--force` cannot be used together, since `--force` requires a database connection to check if the migration has been applied before reverting it.

In PowerShell, use the `-Connection` and `-Offline` parameters:

```powershell
Remove-Migration -Connection "Server=prod;Database=MyDb;..."
Remove-Migration -Offline
Drop-Database -Connection "Server=test;Database=MyDb;..." -Force
```

<a name="dotnet-ef-config-file"></a>

### Configuration file for dotnet ef

The `dotnet ef` command-line tool now supports loading default option values from a `.config/dotnet-ef.json` configuration file. This eliminates the need to repeatedly specify the same options — such as `--project` and `--startup-project` — across every command invocation.

When you run `dotnet ef`, the tool searches for a `.config/dotnet-ef.json` file by walking up the directory tree from the current working directory. The first file found is used. Here's an example configuration file:

```json
{
  "project": "src/App.Infrastructure",
  "startupProject": "src/App.Api",
  "framework": "net11.0",
  "configuration": "Debug",
  "context": "AppDbContext",
  "runtime": "win-x64",
  "verbose": true,
  "noColor": false,
  "prefixOutput": false
}
```

Explicit command-line options always take precedence over configuration file values. Path values for `project` and `startupProject` are resolved relative to the parent of the `.config` directory containing the file. The file must contain strict JSON: comments, trailing commas, and unknown or incorrectly cased property names are rejected.

For more information, see [Configuration file](xref:core/cli/dotnet#configuration-file).

<a name="pmc-nobuild"></a>

### `-NoBuild` for PMC migrations commands

Starting with EF Core 11, the Package Manager Console `Add-Migration` and `Update-Database` commands support the `-NoBuild` switch, which skips the project build step before running the command.

This is useful when a build succeeds but produces warnings that Visual Studio's Package Manager Console treats as errors (such as NuGet vulnerability warnings), which would otherwise block the commands from running:

```powershell
Add-Migration MyMigration -NoBuild
Update-Database -NoBuild
```

Only use `-NoBuild` when the project is already up-to-date, since running with a stale build may produce unexpected results.

For more information, see the [PMC tools reference](xref:core/cli/powershell).

<a name="dotnet-ef-context-wildcard"></a>

### Wildcard context support for migration commands

When a project defines multiple `DbContext` types, some `dotnet ef` commands accept a wildcard (`*`) as the value of the `--context` option to target all contexts at once, instead of running the command separately for each one. In EF Core 11.0, the commands that support the wildcard are:

* `dotnet ef database update` — applies migrations to the database of every context.
* `dotnet ef migrations script` — generates and concatenates a script for every context.
* `dotnet ef database drop` — drops the database for every context; this requires `--force`, and can't be combined with `--dry-run`.

For example, the following command applies migrations for all contexts in the project:

```dotnetcli
dotnet ef database update --context "*"
```

Other commands, such as `dotnet ef migrations list` and `dotnet ef migrations bundle`, don't support the wildcard in EF Core 11.0; run them once for each context instead. For more information, see [Running a command for all contexts](xref:core/cli/dotnet#running-a-command-for-all-contexts).

## Change tracking and DbContext configuration

<a name="get-entries-for-state"></a>

### Getting tracked entries by state

The new <xref:Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.GetEntriesForState*?displayProperty=nameWithType> method returns the tracked entries in the specified states, optionally filtered to an entity type with the generic overload. Unlike <xref:Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.Entries*>, it doesn't call `DetectChanges()`, so it's cheap to call repeatedly, but it only sees state changes that have already been detected:

[!code-csharp[Using_ChangeTracker_GetEntriesForState_1](../../../../samples/core/ChangeTracking/AccessingTrackedEntities/Samples.cs?name=Using_ChangeTracker_GetEntriesForState_1)]

For more information, see [Getting entries in specific states](xref:core/change-tracking/entity-entries#getting-entries-in-specific-states).

<a name="remove-dbcontext"></a>

### Removing DbContext registrations

The new <xref:Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.RemoveDbContext*> method removes a context registration, and its configuration, from an <xref:Microsoft.Extensions.DependencyInjection.IServiceCollection>. This is useful in tests, to replace the database provider configured by the application with a different one:

[!code-csharp[RemoveDbContext](../../../../samples/core/Miscellaneous/ConfiguringDbContext/ConfigureDbContextSample.cs?name=RemoveDbContext)]

Pass `removeConfigurationOnly: true` to remove only the configuration, keeping the context registration itself. For more information, see [Removing a DbContext registration](xref:core/dbcontext-configuration/index#removing-a-dbcontext-registration) and [Replacing the provider registered in dependency injection](xref:core/testing/testing-without-the-database#replacing-the-provider-registered-in-dependency-injection).

<a name="pooled-factory-configure"></a>

### Pooled factory without a configuration delegate

<xref:Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddPooledDbContextFactory*> now has an overload without an options delegate, so a pooled factory can use configuration supplied separately with <xref:Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.ConfigureDbContext*>:

[!code-csharp[PooledFactoryWithConfigureDbContext](../../../../samples/core/Miscellaneous/ConfiguringDbContext/ConfigureDbContextSample.cs?name=PooledFactoryWithConfigureDbContext)]

For more information, see [Pooled DbContext factory with ConfigureDbContext](xref:core/dbcontext-configuration/index#pooled-dbcontext-factory-with-configuredbcontext).

## Other improvements

* The EF command-line tool now writes all logging and status messages to standard error, reserving standard output only for the command's actual expected output. For example, when generating a migration SQL script with `dotnet ef migrations script`, only the SQL is written to standard output.
* A new analyzer, `EF1004`, and code fix warn when <xref:System.Linq.AsyncEnumerable.ToAsyncEnumerable*> is used on EF queries; it executes the query synchronously and wraps the results, whereas <xref:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsAsyncEnumerable*> executes it asynchronously. See [AsAsyncEnumerable versus ToAsyncEnumerable](xref:core/miscellaneous/async#asasyncenumerable-versus-toasyncenumerable) ([#37670](https://github.com/dotnet/efcore/issues/37670), many thanks to [@m-x-shokhzod](https://github.com/m-x-shokhzod)).
