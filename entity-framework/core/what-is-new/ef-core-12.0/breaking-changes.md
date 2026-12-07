---
title: Breaking changes in EF Core 12 (EF12) - EF Core
description: List of breaking changes introduced in Entity Framework Core 12 (EF12)
author: ajcvickers
ms.date: 12/07/2026
uid: core/what-is-new/ef-core-12.0/breaking-changes
---

# Breaking changes in EF Core 12 (EF12)

This page documents API and behavior changes that have the potential to break existing applications updating from EF Core 11 to EF Core 12. Make sure to review earlier breaking changes if updating from an earlier version of EF Core:

- [Breaking changes in EF Core 11](xref:core/what-is-new/ef-core-11.0/breaking-changes)
- [Breaking changes in EF Core 10](xref:core/what-is-new/ef-core-10.0/breaking-changes)
- [Breaking changes in EF Core 9](xref:core/what-is-new/ef-core-9.0/breaking-changes)
- [Breaking changes in EF Core 8](xref:core/what-is-new/ef-core-8.0/breaking-changes)

## Summary

| **Breaking change**                                                                                                                           | **Impact** |
|:--------------------------------------------------------------------------------------------------------------------------------------------- | -----------|
| [`migrations add --output-dir` now also places the model snapshot](#migrations-snapshot-output-dir)                                           | Low        |
| [`FromSql` and `SqlQuery` now throw for same-named `DbParameter`s that are referenced by name in the SQL](#fromsql-duplicate-parameter-names) | Low        |

## Low-impact changes

<a name="migrations-snapshot-output-dir"></a>

### `migrations add --output-dir` now also places the model snapshot

[Tracking Issue #24339](https://github.com/dotnet/efcore/issues/24339)

#### Old behavior

`dotnet ef migrations add --output-dir <dir>` (and `Add-Migration -OutputDir <dir>`) put the migration and its designer file in `<dir>`, but the model snapshot (`<Context>ModelSnapshot.cs`) was written to the directory of the existing snapshot. When there was no existing snapshot, or it couldn't be found, the snapshot was written to a directory derived from its namespace. This could be outside `<dir>`, and for a namespace containing dots it was a folder tree such as `my/project/Db/Migrations`.

For example, after migrations had been added to `Migrations/2025`, `dotnet ef migrations add Next -o Migrations/2026` created the new migration in `Migrations/2026` and left the snapshot in `Migrations/2025`.

#### New behavior

When `--output-dir` is specified, the model snapshot is written to that directory as well, together with the migration and designer files. This applies to relative paths, to paths outside the project directory, to absolute paths, and when `--namespace` is also specified.

EF doesn't move or delete the previous snapshot. If the context's existing snapshot is in a different file, the project now contains two snapshot classes with the same name and doesn't compile until you delete the old file.

If a file with the snapshot's name already exists in the output directory and the context has no snapshot, such as the snapshot of another `DbContext`, the command fails instead of overwriting it. If the context does have a snapshot, an existing file in the output directory is overwritten with the updated snapshot.

With `--dry-run`, nothing is written.

#### Why

The `--output-dir` option is documented as the directory to put the generated files in, and having the snapshot elsewhere was surprising. It was hard to fix by hand: deleting the output folder to start over left a snapshot behind, and moving the migration files left the project with a snapshot in the wrong place. See [#24339](https://github.com/dotnet/efcore/issues/24339), [#28316](https://github.com/dotnet/efcore/issues/28316) and [#32738](https://github.com/dotnet/efcore/issues/32738).

#### Mitigations

- If you pass a different `--output-dir` for each batch of migrations, for example `Migrations/2025` and then `Migrations/2026`, delete the previous snapshot file after each `migrations add`, or use the same output directory for every migration. Omit `--output-dir` to keep new files beside the existing ones.
- If your project lists compile items explicitly, include the new snapshot file and remove the old one.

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

Starting with EF Core 12, a `DbParameter` whose name is written directly in the SQL is never renamed, even if the SQL also refers to it positionally. This applies to the SQL passed to `FromSqlRaw` and `SqlQueryRaw`, and also to the literal text of the interpolated strings passed to `FromSql`, `FromSqlInterpolated` and `SqlQuery`. EF Core finds these names before it processes the query, by looking for the name after `@`, `:`, `$` or `?`, and every other parameter avoids them. A `DbParameter` that the SQL only refers to positionally (for example `{0}`) is renamed if its name is taken, and so are the parameters that EF Core generates, such as `p0`, so a clash with a name written in the SQL is no longer a problem.

An <xref:System.InvalidOperationException> is thrown only when two different `DbParameter` instances both have their name written in the SQL and have the same name, because nothing can be renamed to make that work. This also applies when the parameters have equal values.

Queries that refer to the parameters only positionally, or that use a distinct name for each parameter, are not affected, and neither is using the same `DbParameter` instance more than once. In an interpolated string, each interpolated value is referred to positionally, so `FromSql`, `FromSqlInterpolated` and `SqlQuery` are only affected if the literal text of the string also names a `DbParameter` that is passed as an interpolated value.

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
