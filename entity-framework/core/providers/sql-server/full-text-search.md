---
title: Microsoft SQL Server Database Provider - Full-Text Search - EF Core
description: Using full-text search with the Entity Framework Core Microsoft SQL Server database provider
author: SamMonoRT
ms.date: 12/10/2026
uid: core/providers/sql-server/full-text-search
---
# Full-Text Search in the SQL Server EF Core Provider

SQL Server provides [full-text search](/sql/relational-databases/search/full-text-search) capabilities that enable sophisticated text search beyond simple `LIKE` patterns. Full-text search supports linguistic matching, inflectional forms, proximity search, and weighted ranking.

EF Core's SQL Server provider supports both full-text search *predicates* (for filtering) and *table-valued functions* (for filtering with ranking).

## Setting up full-text search

Before using full-text search, you must create a [full-text catalog](/sql/t-sql/statements/create-fulltext-catalog-transact-sql) on your database, and a [full-text index](/sql/t-sql/statements/create-fulltext-index-transact-sql) on the columns you want to search.

### [EF Core 11+](#tab/ef-core-11)

> [!NOTE]
> Full-text catalog and index management in migrations was introduced in EF Core 11.

You can configure full-text catalogs and indexes directly in your EF model. When you add a [migration](xref:core/managing-schemas/migrations/index), EF will generate the appropriate SQL to create (or alter) the catalog and index for you.

First, define a full-text catalog on the model, then configure a full-text index on your entity type:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.HasFullTextCatalog("ftCatalog");

    modelBuilder.Entity<Article>()
        .HasFullTextIndex(a => a.Contents)
        .UseKeyIndex("PK_Articles")
        .UseCatalog("ftCatalog");
}
```

The `UseKeyIndex()` method specifies the unique, non-nullable, single-column index used as the full-text key for the table (typically the primary key index). `UseCatalog()` assigns the full-text index to a specific catalog.

You can also configure multiple columns and additional options such as per-column languages and change tracking:

```csharp
modelBuilder.Entity<Article>()
    .HasFullTextIndex(a => new { a.Title, a.Contents })
    .UseKeyIndex("PK_Articles")
    .UseCatalog("ftCatalog")
    .HasChangeTracking(FullTextChangeTracking.Manual)
    .UseLanguage("Title", "English")
    .UseLanguage("Contents", "French");
```

The full-text catalog can also be configured as the default catalog, and with accent sensitivity:

```csharp
modelBuilder.HasFullTextCatalog("ftCatalog")
    .IsDefault()
    .IsAccentSensitive(false);
```

### [Older versions](#tab/older-versions)

On older versions of EF Core, you can set up full-text search by adding raw SQL to a migration. Add an empty migration and then edit it to include the full-text catalog and index creation SQL:

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql(
        sql: "CREATE FULLTEXT CATALOG ftCatalog AS DEFAULT;",
        suppressTransaction: true);

    migrationBuilder.Sql(
        sql: "CREATE FULLTEXT INDEX ON Articles(Contents) KEY INDEX PK_Articles;",
        suppressTransaction: true);
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql(
        sql: "DROP FULLTEXT INDEX ON Articles;",
        suppressTransaction: true);

    migrationBuilder.Sql(
        sql: "DROP FULLTEXT CATALOG ftCatalog;",
        suppressTransaction: true);
}
```

---

For more information, see the [SQL Server full-text search documentation](/sql/relational-databases/search/get-started-with-full-text-search).

## Full-text predicates

EF Core supports the `FREETEXT()` and `CONTAINS()` predicates, which are used in `Where()` clauses to filter results.

### FREETEXT()

`FREETEXT()` performs a less strict matching, searching for words based on their meaning, including inflectional forms (such as verb tenses and noun plurals):

```csharp
var articles = await context.Articles
    .Where(a => EF.Functions.FreeText(a.Contents, "veggies"))
    .ToListAsync();
```

This translates to:

```sql
SELECT [a].[Id], [a].[Title], [a].[Contents]
FROM [Articles] AS [a]
WHERE FREETEXT([a].[Contents], N'veggies')
```

You can optionally specify a language term:

```csharp
var articles = await context.Articles
    .Where(a => EF.Functions.FreeText(a.Contents, "veggies", "English"))
    .ToListAsync();
```

### CONTAINS()

`CONTAINS()` performs more precise matching and supports more sophisticated search criteria, including prefix terms, proximity search, and weighted terms:

```csharp
// Simple search
var articles = await context.Articles
    .Where(a => EF.Functions.Contains(a.Contents, "veggies"))
    .ToListAsync();

// Prefix search (words starting with "vegg")
var articles = await context.Articles
    .Where(a => EF.Functions.Contains(a.Contents, "\"vegg*\""))
    .ToListAsync();

// Phrase search
var articles = await context.Articles
    .Where(a => EF.Functions.Contains(a.Contents, "\"fresh vegetables\""))
    .ToListAsync();
```

This translates to:

```sql
SELECT [a].[Id], [a].[Title], [a].[Contents]
FROM [Articles] AS [a]
WHERE CONTAINS([a].[Contents], N'veggies')
```

For more information on `CONTAINS()` query syntax, see the [SQL Server CONTAINS documentation](/sql/t-sql/queries/contains-transact-sql).

## Full-text table-valued functions

> [!NOTE]
> Full-text table-valued functions were added in EF Core 11.

While the predicates above are useful for filtering, they don't provide ranking information. SQL Server's table-valued functions [`FREETEXTTABLE()`](/sql/relational-databases/system-functions/freetexttable-transact-sql) and [`CONTAINSTABLE()`](/sql/relational-databases/system-functions/containstable-transact-sql) return the full-text key of each matching row, along with a ranking score that indicates how well the row matches the search query.

### FreeTextTable()

<xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.FreeTextTable*> is the table-valued function version of `FreeText()`. It returns <xref:Microsoft.EntityFrameworkCore.Query.FullTextSearchResult`1>, which contains the full-text <xref:Microsoft.EntityFrameworkCore.Query.FullTextSearchResult`1.Key> of the matching row and its <xref:Microsoft.EntityFrameworkCore.Query.FullTextSearchResult`1.Rank>. The results don't contain the entities themselves; to get them, join the results back to the table on the key:

<!--
var results = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>("veggies", topN: 10),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .OrderByDescending(r => r.Rank)
    .ToListAsync();

foreach (var result in results)
{
    Console.WriteLine($"Article {result.Article.Id} with rank {result.Rank}");
}
-->
[!code-csharp[FreeTextTable](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=FreeTextTable)]

This translates to:

```sql
SELECT [a].[Id], [a].[Contents], [a].[Title], [f].[RANK] AS [Rank]
FROM [Articles] AS [a]
INNER JOIN FREETEXTTABLE([Articles], *, @p, @p1) AS [f] ON [a].[Id] = [f].[KEY]
ORDER BY [f].[RANK] DESC
```

Note that you must provide the generic type parameters: `Article` is the entity type being searched, and `int` is the type of the full-text key column specified when creating the index (via `UseKeyIndex()`), which is the value returned by `FREETEXTTABLE()`.

The above automatically searches across all columns registered for full-text searching and returns the top 10 matches. You can also provide a specific column to search:

<!--
var results = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .OrderByDescending(r => r.Rank)
    .ToListAsync();
-->
[!code-csharp[FreeTextTableColumn](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=FreeTextTableColumn)]

... or multiple columns:

<!--
var results = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>("veggies", a => new { a.Title, a.Contents }),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .OrderByDescending(r => r.Rank)
    .ToListAsync();
-->
[!code-csharp[FreeTextTableColumns](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=FreeTextTableColumns)]

This translates to:

```sql
SELECT [a].[Id], [a].[Contents], [a].[Title], [f].[RANK] AS [Rank]
FROM [Articles] AS [a]
INNER JOIN FREETEXTTABLE([Articles], ([Title], [Contents]), @p) AS [f] ON [a].[Id] = [f].[KEY]
ORDER BY [f].[RANK] DESC
```

### ContainsTable()

<xref:Microsoft.EntityFrameworkCore.SqlServerQueryableExtensions.ContainsTable*> is the table-valued function version of `Contains()`, supporting the same sophisticated search syntax while also providing ranking information. It also returns <xref:Microsoft.EntityFrameworkCore.Query.FullTextSearchResult`1>, which you join back to the table:

<!--
var results = await context.Articles
    .Join(
        context.Articles.ContainsTable<Article, int>("veggies OR fruits"),
        a => a.Id,
        ctt => ctt.Key,
        (a, ctt) => new { Article = a, ctt.Rank })
    .OrderByDescending(r => r.Rank)
    .ToListAsync();
-->
[!code-csharp[ContainsTable](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=ContainsTable)]

### Limiting results

Both table-valued functions support a `topN` parameter to limit the number of results to the top-ranked matches:

<!--
var results = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents, topN: 10),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .OrderByDescending(r => r.Rank)
    .ToListAsync();
-->
[!code-csharp[TopN](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=TopN)]

### Specifying a language

Both table-valued functions support specifying a language term for linguistic matching:

<!--
var results = await context.Articles
    .Join(
        context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents, languageTerm: "English"),
        a => a.Id,
        ftt => ftt.Key,
        (a, ftt) => new { Article = a, ftt.Rank })
    .ToListAsync();
-->
[!code-csharp[LanguageTerm](../../../../samples/core/SqlServer/FullTextSearch/FullTextSearchSample.cs?name=LanguageTerm)]

## When to use predicates vs table-valued functions

Feature                           | Predicates (`FreeText()`, `Contains()`) | Table-valued functions (`FreeTextTable()`, `ContainsTable()`)
--------------------------------- | --------------------------------------- | -------------------------------------------------------------
Provides ranking                  | ❌ No                                   | ✅ Yes
Performance for large result sets | Better for filtering                    | Better for ranking and sorting
Returns entities                  | ✅ Yes (filters the entity query)       | ❌ No (returns key and rank; join back to get entities)
Use in `Where()` clause           | ✅ Yes                                  | ❌ No (use as a source)

Use predicates when you simply need to filter results based on full-text search criteria. Use table-valued functions when you need ranking information to order results by relevance or display relevance scores to users.
