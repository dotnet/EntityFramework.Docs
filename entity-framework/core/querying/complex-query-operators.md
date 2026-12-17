---
title: Complex Query Operators - EF Core
description: In-depth information on the more complex LINQ query operators when using Entity Framework Core
author: SamMonoRT
ms.date: 12/10/2026
uid: core/querying/complex-query-operators
---
# Complex Query Operators

Language Integrated Query (LINQ) contains many complex operators, which combine multiple data sources or does complex processing. Not all LINQ operators have suitable translations on the server side. Sometimes, a query in one form translates to the server but if written in a different form doesn't translate even if the result is the same. This page describes some of the complex operators and their supported variations. In future releases, we may recognize more patterns and add their corresponding translations. It's also important to keep in mind that translation support varies between providers. A particular query, which is translated in SqlServer, may not work for SQLite databases.

> [!TIP]
> You can view this article's [sample](https://github.com/dotnet/EntityFramework.Docs/tree/main/samples/core/Querying/ComplexQuery) on GitHub.

## Join

The LINQ Join operator allows you to connect two data sources based on the key selector for each source, generating a tuple of values when the key matches. It naturally translates to `INNER JOIN` on relational databases. While the LINQ Join has outer and inner key selectors, the database requires a single join condition. So EF Core generates a join condition by comparing the outer key selector to the inner key selector for equality.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#Join)]

```sql
SELECT [p].[PersonId], [p].[Name], [p].[PhotoId], [p0].[PersonPhotoId], [p0].[Caption], [p0].[Photo]
FROM [PersonPhoto] AS [p0]
INNER JOIN [Person] AS [p] ON [p0].[PersonPhotoId] = [p].[PhotoId]
```

Further, if the key selectors are anonymous types, EF Core generates a join condition to compare equality component-wise.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#JoinComposite)]

```sql
SELECT [p].[PersonId], [p].[Name], [p].[PhotoId], [p0].[PersonPhotoId], [p0].[Caption], [p0].[Photo]
FROM [PersonPhoto] AS [p0]
INNER JOIN [Person] AS [p] ON ([p0].[PersonPhotoId] = [p].[PhotoId] AND ([p0].[Caption] = N'SN'))
```

## GroupJoin

The LINQ GroupJoin operator allows you to connect two data sources similar to Join, but it creates a group of inner values for matching outer elements. Executing a query like the following example generates a result of `Blog` & `IEnumerable<Post>`. Since databases (especially relational databases) don't have a way to represent a collection of client-side objects, GroupJoin doesn't translate to the server in many cases. It requires you to get all of the data from the server to do GroupJoin without a special selector (first query below). But if the selector is limiting data being selected then fetching all of the data from the server may cause performance issues (second query below). That's why EF Core doesn't translate GroupJoin.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#GroupJoin)]

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#GroupJoinComposed)]

EF Core does translate GroupJoin when the result selector reduces each group to a single value. For example, the following query projects the first matching blog for each person. Since `FirstOrDefault` is applied to a projection of a reference type (an anonymous type in this case), `Blog` is `null` for people who don't own any blogs:

<!--
var query = context.Set<Person>()
    .GroupJoin(
        context.Blogs,
        person => person.PersonId,
        blog => blog.OwnerId,
        (person, blogs) => new
        {
            person.Name,
            Blog = blogs.Select(b => new { b.Url, b.Rating }).FirstOrDefault()
        });
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=GroupJoinFirstOrDefault)]

```sql
SELECT [p].[Name], [b1].[Url], [b1].[Rating], [b1].[c]
FROM [Person] AS [p]
LEFT JOIN (
    SELECT [b0].[Url], [b0].[Rating], [b0].[c], [b0].[OwnerId]
    FROM (
        SELECT [b].[Url], [b].[Rating], 1 AS [c], [b].[OwnerId], ROW_NUMBER() OVER(PARTITION BY [b].[OwnerId] ORDER BY [b].[BlogId]) AS [row]
        FROM [Blogs] AS [b]
    ) AS [b0]
    WHERE [b0].[row] <= 1
) AS [b1] ON [p].[PersonId] = [b1].[OwnerId]
```

If a value type is projected instead (for example, `blogs.Select(b => b.BlogId).FirstOrDefault()`), the default value of that type (`0`) is returned when there's no match.

## SelectMany

The LINQ SelectMany operator allows you to enumerate over a collection selector for each outer element and generate tuples of values from each data source. In a way, it's a join but without any condition so every outer element is connected with an element from the collection source. Depending on how the collection selector is related to the outer data source, SelectMany can translate into various different queries on the server side.

### Collection selector doesn't reference outer

When the collection selector isn't referencing anything from the outer source, the result is a cartesian product of both data sources. It translates to `CROSS JOIN` in relational databases.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#SelectManyConvertedToCrossJoin)]

```sql
SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], [p].[PostId], [p].[AuthorId], [p].[BlogId], [p].[Content], [p].[Rating], [p].[Title]
FROM [Blogs] AS [b]
CROSS JOIN [Posts] AS [p]
```

### Collection selector references outer in a where clause

When the collection selector has a where clause, which references the outer element, then EF Core translates it to a database join and uses the predicate as the join condition. Normally this case arises when using collection navigation on the outer element as the collection selector. If the collection is empty for an outer element, then no results would be generated for that outer element. But if `DefaultIfEmpty` is applied on the collection selector then the outer element will be connected with a default value of the inner element. Because of this distinction, this kind of queries translates to `INNER JOIN` in the absence of `DefaultIfEmpty` and `LEFT JOIN` when `DefaultIfEmpty` is applied.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#SelectManyConvertedToJoin)]

```sql
SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], [p].[PostId], [p].[AuthorId], [p].[BlogId], [p].[Content], [p].[Rating], [p].[Title]
FROM [Blogs] AS [b]
INNER JOIN [Posts] AS [p] ON [b].[BlogId] = [p].[BlogId]

SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], [p].[PostId], [p].[AuthorId], [p].[BlogId], [p].[Content], [p].[Rating], [p].[Title]
FROM [Blogs] AS [b]
LEFT JOIN [Posts] AS [p] ON [b].[BlogId] = [p].[BlogId]
```

### Collection selector references outer in a non-where case

When the collection selector references the outer element, which isn't in a where clause (as the case above), it doesn't translate to a database join. That's why we need to evaluate the collection selector for each outer element. It translates to `APPLY` operations in many relational databases. If the collection is empty for an outer element, then no results would be generated for that outer element. But if `DefaultIfEmpty` is applied on the collection selector then the outer element will be connected with a default value of the inner element. Because of this distinction, this kind of queries translates to `CROSS APPLY` in the absence of `DefaultIfEmpty` and `OUTER APPLY` when `DefaultIfEmpty` is applied. Certain databases like SQLite don't support `APPLY` operators so this kind of query may not be translated.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#SelectManyConvertedToApply)]

```sql
SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], ([b].[Url] + N'=>') + [p].[Title] AS [p]
FROM [Blogs] AS [b]
CROSS APPLY [Posts] AS [p]

SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], ([b].[Url] + N'=>') + [p].[Title] AS [p]
FROM [Blogs] AS [b]
OUTER APPLY [Posts] AS [p]
```

## GroupBy

LINQ GroupBy operators create a result of type `IGrouping<TKey, TElement>` where `TKey` and `TElement` could be any arbitrary type. Furthermore, `IGrouping` implements `IEnumerable<TElement>`, which means you can compose over it using any LINQ operator after the grouping. Since no database structure can represent an `IGrouping`, GroupBy operators have no translation in most cases. When an aggregate operator is applied to each group, which returns a scalar, it can be translated to SQL `GROUP BY` in relational databases. The SQL `GROUP BY` is restrictive too. It requires you to group only by scalar values. The projection can only contain grouping key columns or any aggregate applied over a column. EF Core identifies this pattern and translates it to the server, as in the following example:

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#GroupBy)]

```sql
SELECT [p].[AuthorId] AS [Key], COUNT(*) AS [Count]
FROM [Posts] AS [p]
GROUP BY [p].[AuthorId]
```

EF Core also translates queries where an aggregate operator on the grouping appears in a Where or OrderBy (or other ordering) LINQ operator. It uses `HAVING` clause in SQL for the where clause. The part of the query before applying the GroupBy operator can be any complex query as long as it can be translated to server. Furthermore, once you apply aggregate operators on a grouping query to remove groupings from the resulting source, you can compose on top of it like any other query.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#GroupByFilter)]

```sql
SELECT [p].[AuthorId] AS [Key], COUNT(*) AS [Count]
FROM [Posts] AS [p]
GROUP BY [p].[AuthorId]
HAVING COUNT(*) > 0
ORDER BY [p].[AuthorId]
```

### Aggregate functions

Aggregate functions are typically used in the projection after `GroupBy`. Each aggregate produces a scalar value, so the projection can contain both the grouping key and aggregate results. The standard LINQ aggregate operators EF Core supports are as follows:

| .NET                     | SQL           |
|--------------------------|---------------|
| Average(x => x.Property) | AVG(Property) |
| Count()                  | COUNT(*)      |
| LongCount()              | COUNT(*)      |
| Max(x => x.Property)     | MAX(Property) |
| Min(x => x.Property)     | MIN(Property) |
| Sum(x => x.Property)     | SUM(Property) |

Additional aggregate operators may be supported. Check your provider docs for more function mappings.

To get the element with the largest or smallest value of a key, rather than the value itself, use <xref:System.Linq.Queryable.MaxBy*> and <xref:System.Linq.Queryable.MinBy*>, or their asynchronous counterparts <xref:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MaxByAsync*> and <xref:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.MinByAsync*>. The key selector can itself contain an aggregate:

<!--
var blogWithMostPosts = await context.Blogs.MaxByAsync(b => b.Posts.Count());
var lowestRatedPost = await context.Posts.MinByAsync(p => p.Rating);
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=MaxByMinBy)]

```sql
SELECT TOP(1) [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url]
FROM [Blogs] AS [b]
ORDER BY (
    SELECT COUNT(*)
    FROM [Posts] AS [p]
    WHERE [b].[BlogId] = [p].[BlogId]) DESC

SELECT TOP(1) [p].[PostId], [p].[AuthorId], [p].[BlogId], [p].[Content], [p].[Rating], [p].[Title]
FROM [Posts] AS [p]
ORDER BY [p].[Rating]
```

> [!NOTE]
> Translation of `MaxBy` and `MinBy` was added in EF Core 11.

Some aggregate functions allow their input to be composed. Depending on the provider, `Where` can filter the input, `OrderBy` can specify its ordering, and `Distinct` can remove duplicates. The following query illustrates these shapes:

```csharp
var query = context.Posts
    .GroupBy(p => p.AuthorId)
    .Select(g => new
    {
        g.Key,
        Count = g.Count(),
        DistinctBlogCount = g.Select(p => p.BlogId).Distinct().Count(),
        OrderedTitles = string.Join(
            "|",
            g.OrderBy(p => p.Title).Select(p => p.Title)),
        FilteredTitles = string.Join(
            "|",
            g.Where(p => p.Rating >= 4).Select(p => p.Title))
    });
```

The supported aggregate functions and compositions vary by provider. Consult the provider's function mappings to determine which forms are translated.

Standard LINQ aggregate operators have `IQueryable` overloads and can be applied directly to an entire query. Some provider-specific aggregate functions expose only `IEnumerable` overloads and therefore can only be used within a grouping. To apply one of these functions to an entire query, group by a constant:

```csharp
var standardDeviation = context.Posts
    .GroupBy(_ => 1)
    .Select(g => EF.Functions.StandardDeviationSample(g.Select(p => p.Rating)))
    .FirstOrDefault();
```

The constant creates a single group over the query results. If the source contains no rows, no group is created and `FirstOrDefault` returns the default value.

> [!NOTE]
> EF Core doesn't currently support mapping user-defined aggregate functions. This is tracked by [issue #27934](https://github.com/dotnet/efcore/issues/27934).

Even though there is no database structure to represent an `IGrouping`, in some cases, EF Core 7.0 and newer can create the groupings after the results are returned from the database. This is similar to how the [`Include`](xref:core/querying/related-data/eager) operator works when including related collections. The following LINQ query uses the GroupBy operator to group the results by the value of their Price property.

```csharp
var query = context.Books.GroupBy(s => s.Price);
```

```sql
SELECT [b].[Price], [b].[Id], [b].[AuthorId]
FROM [Books] AS [b]
ORDER BY [b].[Price]
```

In this case, the GroupBy operator doesn't translate directly to a `GROUP BY` clause in the SQL, but instead, EF Core creates the groupings after the results are returned from the server.

### Concatenated groupings

Starting with EF Core 12, `Concat` can combine groupings with different keys, as long as each branch is an ordinary `GroupBy` aggregation. This is useful for computing subtotals and totals in one query. Each branch groups by the key members it needs and sets the others to a `null` constant, so that all branches project the same result type:

```csharp
var byBlogAndAuthor = context.Posts.GroupBy(p => new { BlogId = (int?)p.BlogId, AuthorId = (int?)p.AuthorId, Rating = (int?)null });
var byRating = context.Posts.GroupBy(p => new { BlogId = (int?)null, AuthorId = (int?)null, Rating = (int?)p.Rating });

var result = byBlogAndAuthor.Concat(byRating)
    .Select(g => new { g.Key.BlogId, g.Key.AuthorId, g.Key.Rating, Count = g.Count() });
```

On SQL Server, when the branches group the same source and differ only in which key members are `null`, EF Core translates the whole query to a single `GROUP BY GROUPING SETS` clause:

```sql
SELECT [p].[BlogId], [p].[AuthorId], [p].[Rating], COUNT(*) AS [Count]
FROM [Posts] AS [p]
GROUP BY GROUPING SETS (([p].[BlogId], [p].[AuthorId]), ([p].[Rating]))
```

Other providers translate each branch as its own `GROUP BY` query and combine the branches with `UNION ALL`. A `Where` applied after `Concat` applies to each branch, so it becomes a `HAVING` clause in each one.

`Union` over groupings still isn't translated, and operators between `Concat` and `Select`, such as `OrderBy`, `Distinct`, or `Take`, still aren't supported.

### Top row per group

A common pattern is to select a single row from each group, such as the highest-rated post of each blog, by ordering the group and taking its first element. Starting with EF Core 11, further operators, such as navigation access, can be composed over the result:

<!--
var query = context.Posts
    .GroupBy(p => p.BlogId)
    .Select(g => g.OrderByDescending(p => p.Rating).First())
    .Select(p => new { p.Blog.Url, p.Title, p.Rating });
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=GroupByTopRowPerGroup)]

```sql
SELECT [b].[Url], [p4].[Title], [p4].[Rating]
FROM (
    SELECT [p].[BlogId]
    FROM [Posts] AS [p]
    GROUP BY [p].[BlogId]
) AS [p2]
INNER JOIN [Blogs] AS [b] ON (
    SELECT TOP(1) [p1].[BlogId]
    FROM [Posts] AS [p1]
    WHERE [p2].[BlogId] = [p1].[BlogId]
    ORDER BY [p1].[Rating] DESC) = [b].[BlogId]
LEFT JOIN (
    SELECT [p3].[BlogId], [p3].[Rating], [p3].[Title]
    FROM (
        SELECT [p0].[BlogId], [p0].[Rating], [p0].[Title], ROW_NUMBER() OVER(PARTITION BY [p0].[BlogId] ORDER BY [p0].[Rating] DESC) AS [row]
        FROM [Posts] AS [p0]
    ) AS [p3]
    WHERE [p3].[row] <= 1
) AS [p4] ON [p2].[BlogId] = [p4].[BlogId]
```

## Left join

Relational databases have the concept of a left join, which returns all rows from the left (outer) source, along with any matching rows from the right (inner) source. Starting with .NET 10, LINQ includes a dedicated <xref:System.Linq.Queryable.LeftJoin*> operator, which EF Core 10 and newer translates to `LEFT JOIN`. When there's no matching inner element, the inner parameter of the result selector is `null`:

<!--
var query = context.Set<Person>()
    .LeftJoin(
        context.Blogs,
        person => person.PersonId,
        blog => blog.OwnerId,
        (person, blog) => new { person.Name, Url = blog == null ? null : blog.Url });
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=LeftJoinOperator)]

```sql
SELECT [p].[Name], [b].[Url]
FROM [Person] AS [p]
LEFT JOIN [Blogs] AS [b] ON [p].[PersonId] = [b].[OwnerId]
```

The analogous <xref:System.Linq.Queryable.RightJoin*> operator keeps all the rows from the inner source instead, and is translated to `RIGHT JOIN`.

Before .NET 10, there was no left join operator in LINQ, but a particular pattern in LINQ queries gives the same result. EF Core identifies such patterns and generates the equivalent `LEFT JOIN` on the server side. The pattern involves creating a GroupJoin between both the data sources and then flattening out the grouping by using the SelectMany operator with DefaultIfEmpty on the grouping source to match null when the inner doesn't have a related element. The following example shows what that pattern looks like and what it generates.

[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs#LeftJoin)]

```sql
SELECT [b].[BlogId], [b].[OwnerId], [b].[Rating], [b].[Url], [p].[PostId], [p].[AuthorId], [p].[BlogId], [p].[Content], [p].[Rating], [p].[Title]
FROM [Blogs] AS [b]
LEFT JOIN [Posts] AS [p] ON [b].[BlogId] = [p].[BlogId]
```

The above pattern creates a complex structure in the expression tree. Because of that, EF Core requires you to flatten out the grouping results of the GroupJoin operator in a step immediately following the operator. Even if the GroupJoin-DefaultIfEmpty-SelectMany is used but in a different pattern, we may not identify it as a Left Join.

## Full join

A full (outer) join returns all rows from both sources, matching them where the keys are equal. .NET 11 adds the <xref:System.Linq.Queryable.FullJoin*> LINQ operator, which EF Core 11 translates to `FULL JOIN` on relational databases. Since either side can be missing for a given result, both parameters of the result selector may be `null`, and the result selector must handle both cases:

<!--
var query = context.Set<PersonPhoto>()
    .FullJoin(
        context.Set<Person>(),
        photo => (int?)photo.PersonPhotoId,
        person => person.PhotoId,
        (photo, person) => new
        {
            Caption = photo == null ? null : photo.Caption,
            Name = person == null ? null : person.Name
        });
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=FullJoin)]

```sql
SELECT [p].[Caption], [p0].[Name]
FROM [PersonPhoto] AS [p]
FULL JOIN [Person] AS [p0] ON [p].[PersonPhotoId] = [p0].[PhotoId]
```

The results include the photo that isn't assigned to anyone (with a `null` name), as well as the person without a photo (with a `null` caption). Note that the key selectors must return the same type, so the non-nullable photo key is cast to `int?` to match the nullable foreign key.

> [!NOTE]
> `FullJoin` support was added in EF Core 11. Not all databases support `FULL JOIN`; for example, SQLite supports it starting with version 3.39.0.

## Collection predicates

Predicates over collections, such as <xref:System.Linq.Enumerable.Any*> and <xref:System.Linq.Enumerable.All*>, are commonly translated to SQL subqueries using `EXISTS`. Starting with EF Core 11, the <xref:System.Collections.Generic.List`1.Exists*?displayProperty=nameWithType> method is also translated when used on a collection navigation (or a primitive collection) typed as `List<T>`, in the same way as `Any` with a predicate:

<!--
var query = context.Posts
    .Where(p => p.Tags.Exists(t => t.TagId == "opinion"))
    .Select(p => p.Title);
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=ListExists)]

```sql
SELECT [p].[Title]
FROM [Posts] AS [p]
WHERE EXISTS (
    SELECT 1
    FROM [PostTag] AS [p0]
    WHERE [p].[PostId] = [p0].[PostId] AND [p0].[TagId] = N'opinion')
```

EF Core 11 also translates a parameterless `Any()` call over a `byte[]` property, checking whether the binary value is non-empty:

<!--
var query = context.Set<PersonPhoto>()
    .Where(p => p.Photo.Any())
    .Select(p => p.Caption);
-->
[!code-csharp[Main](../../../samples/core/Querying/ComplexQuery/Program.cs?name=ByteArrayAny)]

On SQL Server, this translates to the following:

```sql
SELECT [p].[Caption]
FROM [PersonPhoto] AS [p]
WHERE DATALENGTH([p].[Photo]) > 0
```

On SQLite, it translates to `length("p"."Photo") > 0`.
