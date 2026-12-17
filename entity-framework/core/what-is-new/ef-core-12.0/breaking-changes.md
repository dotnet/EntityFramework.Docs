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
| [Change-tracking proxies throw when a mapped property setter can't be overridden](#proxy-non-visible-setter) | Medium     |
| [`migrations add --output-dir` now also places the model snapshot](#migrations-snapshot-output-dir) | Low        |

## Medium-impact changes

<a name="proxy-non-visible-setter"></a>

### Change-tracking proxies throw when a mapped property setter can't be overridden

[Tracking Issue #39589](https://github.com/dotnet/efcore/issues/39589)

#### Old behavior

When change-tracking proxies are enabled with `UseChangeTrackingProxies`, a mapped property whose setter can't be overridden by the proxy passed model validation. For example, `public virtual string Name { get; internal set; }` wasn't overridden, so changes made through that setter weren't detected and were silently not saved. The same applied to `init` setters that aren't visible to the proxy.

#### New behavior

Starting with EF Core 12.0, model validation throws an `InvalidOperationException` when change-tracking proxies are used and the setter of a mapped scalar property, or of the mapped indexer property, isn't visible to the proxy assembly `DynamicProxyGenAssembly2`. Key properties and properties on owned types are validated like any other property.

This also applies when the model is built at design time, for example by `dotnet ef migrations add` or `dotnet ef dbcontext optimize`. A compiled model that was generated before this change keeps failing validation until it is regenerated.

The following aren't validated, because the setter isn't intercepted or the change is never saved:

- entity types that raise both change notifications themselves;
- keyless entity types;
- properties that are never saved, such as computed columns and row versions.

Lazy-loading proxies aren't affected, because they don't intercept scalar properties. Getter-only properties are still skipped.

#### Why

Changes made through a setter that the proxy couldn't override were never tracked, so they were lost without any error. Validating the model reports the problem when the model is built instead of when data is silently lost.

#### Mitigations

If your application uses change-tracking proxies, check whether any mapped property has a setter that isn't `public`, `protected`, or `protected internal`, including keys and the indexer. For each one, choose one of the following:

- Make the setter visible to the proxy assembly: make it `public`, `protected`, or `protected internal`, or add `[assembly: InternalsVisibleTo("DynamicProxyGenAssembly2")]` to the assembly that declares the entity type. A strong-named assembly must specify the proxy assembly's public key.
- Implement `INotifyPropertyChanged` and `INotifyPropertyChanging` on the entity type, so the proxy doesn't need to override the setter.
- If you use compiled models, regenerate them. A compiled model generated before this change isn't validated until it's regenerated.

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
