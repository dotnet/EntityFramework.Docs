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
| [Convention builders return `null` or `false` instead of throwing for CLR member type conflicts](#convention-clr-member-type-conflict) | Low        |
| [Period properties of a non-temporal entity type are now written by EF](#temporal-period-value-generation) | Low        |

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

<a name="convention-clr-member-type-conflict"></a>

### Convention builders return `null` or `false` instead of throwing for CLR member type conflicts

[Tracking Issue #27316](https://github.com/dotnet/efcore/issues/27316)

#### Old behavior

Previously, when a non-explicit model-building convention asked for a property whose type differed from a CLR member of the same name, EF Core threw a `PropertyWrongClrType` exception. For example, the temporal convention requested a `DateTime` shadow property named `PeriodStart` on an entity type with a `DateOnly` `PeriodStart` property, and this threw even when the period columns were renamed. <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionTypeBaseBuilder.CanHaveProperty*> returned `true` for a property whose name matched an existing property of another type.

#### New behavior

Starting with EF Core 12.0, the non-explicit overloads of <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionTypeBaseBuilder.Property*> and <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionTypeBaseBuilder.PrimitiveCollection*> (and the complex type equivalents) return `null` instead of throwing. <xref:Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure.IConventionTypeBaseBuilder.CanHaveProperty*> returns `false`. The same applies to the non-explicit `HasDiscriminator` overloads and to `CanSetDiscriminator`. Explicit configuration, such as calling the `Property` method on the fluent API, still throws `PropertyWrongClrType`.

#### Why

A convention that hits a CLR member with the same name but a different type shouldn't fail the whole model build. Returning `null` or `false` lets the convention skip the property, and explicit configuration still reports the conflict.

#### Mitigations

Custom conventions that call `CanHaveProperty` before `Property` should handle a `null` return and skip the property. Conventions that relied on the exception to detect a conflict should check the return value instead. Explicit configuration isn't affected.

<a name="temporal-period-value-generation"></a>

### Period properties of a non-temporal entity type are now written by EF

[Tracking Issue #27316](https://github.com/dotnet/efcore/issues/27316)

#### Old behavior

When an entity type stopped being temporal with `IsTemporal(false)`, period properties that remained in the model kept `ValueGenerated.OnAddOrUpdate`. EF Core omitted them from `INSERT` and `UPDATE` statements, so SQL Server generated no value for them. This applied to CLR `DateTime` properties used as periods and to shadow period properties that were configured explicitly.

#### New behavior

Starting with EF Core 12.0, these period properties are configured with `ValueGenerated.Never`, or with whatever value generation the other conventions give them. EF Core writes these columns on insert and update. The model snapshot no longer contains `.ValueGeneratedOnAddOrUpdate()` for these properties, but no migration operation is generated for the change.

#### Why

Period properties of a table that is no longer temporal are ordinary columns. Keeping them as `OnAddOrUpdate` after `IsTemporal(false)` caused EF Core to leave them out of the statements even though the table no longer generates their values.

#### Mitigations

If the column has no default value, an insert can now fail because EF Core writes a value that it previously omitted. Either give the column a default value, or provide a value for the property before saving. If the property is no longer needed, remove it from the model.
