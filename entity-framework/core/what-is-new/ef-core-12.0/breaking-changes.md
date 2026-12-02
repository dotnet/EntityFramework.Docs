---
title: Breaking changes in EF Core 12 (EF12) - EF Core
description: List of breaking changes introduced in Entity Framework Core 12 (EF12)
author: ajcvickers
ms.date: 11/10/2026
uid: core/what-is-new/ef-core-12.0/breaking-changes
---

# Breaking changes in EF Core 12 (EF12)

This page documents API and behavior changes that have the potential to break existing applications updating from EF Core 11 to EF Core 12. Make sure to review earlier breaking changes if updating from an earlier version of EF Core:

- [Breaking changes in EF Core 11](xref:core/what-is-new/ef-core-11.0/breaking-changes)
- [Breaking changes in EF Core 10](xref:core/what-is-new/ef-core-10.0/breaking-changes)
- [Breaking changes in EF Core 9](xref:core/what-is-new/ef-core-9.0/breaking-changes)
- [Breaking changes in EF Core 8](xref:core/what-is-new/ef-core-8.0/breaking-changes)

## Summary

| **Breaking change**                                                                                                      | **Impact** |
|:------------------------------------------------------------------------------------------------------------------------ | -----------|
| [`FromSql` and `SqlQuery` now throw for same-named `DbParameter`s that are referenced by name in the SQL](#fromsql-duplicate-parameter-names) | Low        |

## Low-impact changes

<a name="fromsql-duplicate-parameter-names"></a>

### `FromSql` and `SqlQuery` now throw for same-named `DbParameter`s that are referenced by name in the SQL

[Tracking Issue #32932](https://github.com/dotnet/efcore/issues/32932)

#### Old behavior

When the same query contained more than one `DbParameter` with the same name, EF Core renamed the later parameters so that every parameter sent to the database had a unique name. This is only correct when the SQL refers to the parameters positionally (for example `{0}`), because EF Core then writes the new name into the SQL.

When the SQL referred to a parameter by the name written in the SQL text, the SQL was not changed, so it kept referring to the first parameter with that name. For example, in the following query both subqueries use `@date`, and both therefore used the value of the first parameter:

```csharp
var result = await Enumerable
    .Range(1, 2)
    .Select(index => context
        .Set<TestEntity>()
        .FromSqlRaw(
            "SELECT @date AS Date",
            new SqlParameter("date", new DateOnly(2024, 1, index))))
    .Aggregate(Queryable.Union)
    .ToListAsync();
```

This returned only `2024-01-01` instead of both `2024-01-01` and `2024-01-02`. No error was reported. If the parameters happened to have equal values, the query returned the expected results.

#### New behavior

Starting with EF Core 12, a `DbParameter` whose name is written directly in the SQL passed to `FromSqlRaw` or `SqlQueryRaw` is never renamed. EF Core finds these names before it processes the query, by looking for the name after `@`, `:`, `$` or `?`, and every other parameter avoids them. A `DbParameter` that the SQL only refers to positionally (for example `{0}`) is renamed if its name is taken, and so are the parameters that EF Core generates, such as `p0`, so a clash with a name written in the SQL is no longer a problem.

An <xref:System.InvalidOperationException> is thrown only when two different `DbParameter` instances both have their name written in the SQL and have the same name, because nothing can be renamed to make that work. This also applies when the parameters have equal values.

Queries that refer to the parameters positionally, or that use a distinct name for each parameter, are not affected, and neither is using the same `DbParameter` instance more than once. `FromSql` and `SqlQuery` with interpolated strings always use positional parameters, and are not affected.

#### Why

EF Core cannot change parameter names that are written directly in the SQL, so when two parameters have the same name there, the query cannot be made to use the right value for each of them. Returning wrong results without any error is much worse than throwing, and it was not possible to reliably tell whether the SQL was correct when the parameter values were equal.

#### Mitigations

Use a distinct name for each parameter:

```csharp
var query1 = context
    .Set<TestEntity>()
    .FromSqlRaw("SELECT @date1 AS Date", new SqlParameter("date1", new DateOnly(2024, 1, 1)));

var query2 = context
    .Set<TestEntity>()
    .FromSqlRaw("SELECT @date2 AS Date", new SqlParameter("date2", new DateOnly(2024, 1, 2)));

var result = await query1.Union(query2).ToListAsync();
```

Or, in particular when the queries are generated dynamically, refer to the parameters positionally, which allows EF Core to give each one a unique name:

```csharp
var result = await Enumerable
    .Range(1, 2)
    .Select(index => context
        .Set<TestEntity>()
        .FromSqlRaw(
            "SELECT {0} AS Date",
            new SqlParameter("date", new DateOnly(2024, 1, index))))
    .Aggregate(Queryable.Union)
    .ToListAsync();
```

If the values are plain values rather than `DbParameter` instances, pass them directly (for example `FromSqlRaw("SELECT {0} AS Date", new DateOnly(2024, 1, index))`) or use `FromSqlInterpolated`, in which case EF Core creates and names the parameters.
