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

| **Breaking change**                                                                                 | **Impact** |
|:--------------------------------------------------------------------------------------------------- | -----------|
| [`migrations add --output-dir` now also places the model snapshot](#migrations-snapshot-output-dir) | Low        |
| [A filtered index no longer replaces the index on a foreign key](#filtered-index-foreign-key-index) | Low        |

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

<a name="filtered-index-foreign-key-index"></a>

### A filtered index no longer replaces the index on a foreign key

[Tracking Issue #24237](https://github.com/dotnet/efcore/issues/24237)

#### Old behavior

By convention, EF creates an index on the properties of each foreign key. It doesn't create one when another index already starts with the same properties, and it removes the foreign key's index if such an index is added later. For example, an index on `(PeriodId, CompanyId)` made a separate index on the foreign key property `PeriodId` unnecessary.

This applied even when the other index had a filter:

```csharp
modelBuilder.Entity<Invoice>()
    .HasIndex(i => new { i.PeriodId, i.CompanyId })
    .HasFilter("[CompanyId] > 0");
```

Here, with `PeriodId` as a foreign key, no index on `PeriodId` alone was created. Rows that don't satisfy the filter weren't in any index that a lookup on `PeriodId` could use.

#### New behavior

An index that has a filter, and starts with a foreign key's properties but has more properties after them, no longer counts as covering the foreign key. EF creates the foreign key's own index, in addition to the filtered one. This applies whether the filtered index is added before or after the foreign key, and it is re-evaluated when the filter is added, changed or removed.

A model like the one above now has two indexes: the filtered `(PeriodId, CompanyId)` index and a new `IX_Invoices_PeriodId`. The same applies to a named index on only `PeriodId` with a filter that excludes other rows, such as `HasIndex(i => i.PeriodId, "IX_Active").HasFilter("[CompanyId] > 0")`. The first migration generated after updating contains a `CreateIndex` for each such foreign key.

This also applies to a filter that EF sets by convention, when it excludes rows that a lookup on the foreign key needs. The filter that SQL Server adds to unique indexes over nullable columns (`[A] IS NOT NULL AND [B] IS NOT NULL`) excludes the rows where any of those columns is null. If one of the nullable columns isn't a foreign key column, those rows are excluded even though a lookup on the foreign key needs them. For example, with SQL Server:

```csharp
modelBuilder.Entity<Invoice>()
    .HasIndex(i => new { i.PeriodId, i.CompanyId })   // both int?
    .IsUnique();
```

Here SQL Server filters the index with `[PeriodId] IS NOT NULL AND [CompanyId] IS NOT NULL`, so a new index on `PeriodId` is created if it is a foreign key.

Some cases behave as before:

- An unnamed index on exactly the foreign key's properties is still the foreign key's index, whatever its filter, since the model can't hold a second unnamed index on the same properties.
- A named index on exactly the foreign key's properties is treated like any other index with a filter: the foreign key gets its own index as well, unless the filter only excludes the rows where the foreign key's columns are null. On SQL Server, that includes the index that `dotnet ef dbcontext scaffold` generates for an optional one-to-one relationship, such as `HasIndex(i => i.PeriodId, "IX_Invoices_PeriodId").IsUnique().HasFilter("([PeriodId] IS NOT NULL)")`, which isn't duplicated.
- A filter that EF sets by convention still lets the index cover the foreign key if every nullable column it excludes is one of the foreign key's columns, since a lookup on the foreign key never needs rows with nulls in them. Existing models whose only filters are the ones SQL Server adds, on indexes that start with the foreign key and don't have other nullable columns, are unchanged. The filter is recognized by its value, so it is also recognized when it has the parentheses that SQL Server returns for the filter of an existing index and that `dotnet ef dbcontext scaffold` generates, such as `([PeriodId] IS NOT NULL)`.
- Table-specific filters, which come from the root of a table-sharing hierarchy rather than from the index itself, aren't taken into account.

The new `RelationalForeignKeyIndexConvention` replaces `ForeignKeyIndexConvention` for relational providers, and `SqlServerForeignKeyIndexConvention`, which derives from it, is used for SQL Server. `ForeignKeyIndexConvention` gets a protected virtual `IsPartial(IConventionIndex, IReadOnlyList<IConventionPropertyBase>)` method, which returns `false` by default, and a protected virtual `OnIndexCoverageChanged` method. It also implements `IIndexAnnotationChangedConvention`, with a public virtual `ProcessIndexAnnotationChanged` method that does nothing by default. A convention that derives from it and already declares its own `ProcessIndexAnnotationChanged` method gets a compiler warning about hiding it, and needs to add `override`.

On SQL Server, `SqlServerIndexConvention` now also regenerates the filter that it added to a unique index when the nullability of one of the index's properties changes. Before, the filter kept excluding a column that had been made required after the index was configured, for example `[PeriodId] IS NOT NULL AND [CompanyId] IS NOT NULL` after `CompanyId` was made required. The filter is now `[PeriodId] IS NOT NULL`, which shows up as an index change in the next migration for models configured in this order. A filter that was configured explicitly, or by another convention, is not changed.

#### Why

An index with a filter contains only the rows that satisfy the filter. Queries and constraint checks on a foreign key, such as finding the dependents of a principal or checking for dependents when a principal is deleted, need every row, so the filtered index can't serve them. Without the foreign key's index, such queries scan the table. See [#24237](https://github.com/dotnet/efcore/issues/24237).

#### Mitigations

- In most cases the new index is wanted, and no action is needed other than applying the migration. On a large table, creating the index can take time and may lock the table depending on the database, so review the generated migration before applying it.
- If a SQL Server unique index over nullable columns gets a foreign key index you don't want, make its other columns non-nullable if the data allows it, since the filter then only excludes rows with nulls in the foreign key's columns.
- To keep the previous behavior for your application, use a custom convention that derives from `RelationalForeignKeyIndexConvention`, or `SqlServerForeignKeyIndexConvention` for SQL Server, and overrides `IsPartial` to return `false`.
