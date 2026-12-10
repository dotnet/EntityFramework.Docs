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

| **Breaking change**                                                                                                            | **Impact** |
|:------------------------------------------------------------------------------------------------------------------------------ | -----------|
| [`migrations add --output-dir` now also places the model snapshot](#migrations-snapshot-output-dir)                            | Low        |
| [A stored `NULL` JSON collection is now materialized as `null` for nullable collection properties](#nullable-json-collections) | Low        |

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

<a name="nullable-json-collections"></a>

### A stored `NULL` JSON collection is now materialized as `null` for nullable collection properties

[Tracking Issue #33452](https://github.com/dotnet/efcore/issues/33452)

#### Old behavior

EF didn't distinguish a `null` collection from an empty one for owned collections mapped to a JSON column. When a stored `NULL` was read into a property that has an initializer, the property kept the value from its initializer, so it was never `null`:

```csharp
public class Blog
{
    public int Id { get; set; }
    public List<Post>? Posts { get; set; } = [];
}
```

Changing such a collection between `null` and empty wasn't detected, so the change wasn't saved. `null` was only saved when the owning entity was inserted.

#### New behavior

On relational database providers, an owned collection navigation mapped to JSON whose CLR property is annotated as nullable (here, `List<Post>?` with nullable reference types enabled) is now configured by convention as nullable. For these navigations:

- A stored `NULL` is materialized as `null`, even when the property has an initializer. A stored empty array `[]` is materialized as an empty collection.
- Changing the collection from `null` to a collection, or from a collection to `null`, is detected by change tracking and saved, and `null` is written as JSON `NULL`.
- `Update()`, `Attach()` followed by setting the state to `Modified`, and other ways of marking all properties as modified also write the collection. A disconnected entity whose collection wasn't populated, and so is `null`, now overwrites the stored JSON with `NULL`, like any other nullable property.
- `CollectionEntry.IsModified` reports a change between `null` and a collection. Setting it to `false` restores the original collection.
- In queries, a comparison of the collection to `null`, such as `e.Posts == null`, now checks the collection itself. It used to be rewritten to compare the owner entity with `null`, which logged `PossibleUnintendedCollectionNavigationNullComparisonWarning` and, since the owner is never `null` when the collection is queried through it, didn't find the entities whose collection is `null`. Now it is translated to a check that the JSON column, or the value inside it, is `NULL`, and the warning isn't logged for these collections.

Collections that aren't annotated as nullable, collections whose property has no setter or backing field, and providers other than relational ones behave as before.

Provider and tooling authors are also affected by these API changes:

- `IUpdateEntry.IsModified(INavigation)` is a new member, with a default implementation that returns `false`.
- `RuntimeEntityType.AddNavigation`, which compiled models call, has a new trailing optional `nullable` parameter. Code compiled against the old signature must be recompiled, and overrides of it must be updated.
- `IsRequired` on a collection navigation that isn't owned still fails, but during model validation instead of when it's called.

#### Why

A `null` collection and an empty one have different meanings in many models, and applications couldn't store or read that difference. See [#33452](https://github.com/dotnet/efcore/issues/33452).

#### Mitigations

- Check for `null` where code reads a nullable-annotated JSON collection that previously was never `null`. The property type already says that it can be `null`, so the compiler warns about unchecked uses.
- Queries that compare a nullable collection to `null` now find the entities whose collection is `null`. If a query relied on that comparison never matching, change or remove it.
- When updating disconnected entities, populate the collection, or don't mark it as modified, if `null` shouldn't overwrite the stored JSON.
- If you don't want a `null` collection to be distinguished from an empty one, remove the nullable annotation from the property, or configure the navigation as required, either with the fluent API or with `[Required]` on the property:

```csharp
modelBuilder.Entity<Blog>()
    .Navigation(b => b.Posts)
    .IsRequired();
```

- If you use compiled models, regenerate them to pick up the nullable configuration. Existing compiled models keep working but treat the collections as non-nullable.
