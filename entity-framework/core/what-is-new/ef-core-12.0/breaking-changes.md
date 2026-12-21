---
title: Breaking changes in EF Core 12 (EF12) - EF Core
description: List of breaking changes introduced in Entity Framework Core 12 (EF12)
author: ajcvickers
ms.date: 11/08/2026
uid: core/what-is-new/ef-core-12.0/breaking-changes
---

# Breaking changes in EF Core 12 (EF12)

This page documents API and behavior changes that have the potential to break existing applications updating from EF Core 11 to EF Core 12. Make sure to review earlier breaking changes if updating from an earlier version of EF Core:

- [Breaking changes in EF Core 11](xref:core/what-is-new/ef-core-11.0/breaking-changes)
- [Breaking changes in EF Core 10](xref:core/what-is-new/ef-core-10.0/breaking-changes)
- [Breaking changes in EF Core 9](xref:core/what-is-new/ef-core-9.0/breaking-changes)
- [Breaking changes in EF Core 8](xref:core/what-is-new/ef-core-8.0/breaking-changes)

## Summary

| **Breaking change**                                                                                  | **Impact** |
|:---------------------------------------------------------------------------------------------------- | -----------|
| [`migrations add --output-dir` now also places the model snapshot](#migrations-snapshot-output-dir) | Low        |
| [`ConventionSet` remove and replace operations target the first derived convention type](#conventionset-derived-types) | Low        |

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

<a name="conventionset-derived-types"></a>

### `ConventionSet` replace and remove operations target the first derived convention type

[Tracking Issue #40013](https://github.com/dotnet/efcore/issues/40013)

#### Old behavior

<xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.Replace*>, <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.Remove*>, and the `ConventionSetBuilder` methods that call them matched the requested convention type and all of its subtypes in every convention list. <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.AddBefore*> and <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.AddAfter*> only accepted an anchor type that matched the existing convention or one of its subtypes.

Because of this, a derived convention could be removed or replaced in some lists but left registered for events introduced by its subtype.

#### New behavior

Starting with EF Core 12.0, the operations first find the first registered convention type derived from the requested type. If one is found, only that type is removed or replaced, across all of its registrations. If no derived type is registered, the requested type and its base types are matched instead.

When a convention is replaced, existing registrations are kept in their positions for events the replacement also handles. Registrations for events the replacement doesn't handle are removed, and registrations are added for new events it does handle.

<xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.AddBefore*> and <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.ConventionSet.AddAfter*> now also accept a base type as the anchor. The new convention is inserted before or after the first registered convention whose type is the anchor type, a base type of it, or a derived type of it.

#### Why

Removing or replacing a convention by its base type could leave a derived implementation registered for events introduced by that subtype. Targeting a single concrete type across all lists keeps the convention set consistent. See [#40013](https://github.com/dotnet/efcore/issues/40013) and [#40046](https://github.com/dotnet/efcore/pull/40046).

#### Mitigations

- If your code removes a base convention type and expects its derived convention types to be removed as well, call `Remove` for each derived type explicitly.
- If a replacement convention doesn't implement an event interface that the original convention implemented, the original's registrations for that event are now removed. Make sure the replacement implements every event interface it needs.
