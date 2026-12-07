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
| [Proxies now throw for members whose accessors they cannot override](#proxy-member-visibility)      | Low        |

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

<a name="proxy-member-visibility"></a>

### Proxies now throw for members whose accessors they cannot override

[Tracking Issue #32352](https://github.com/dotnet/efcore/issues/32352) (navigations) and [Tracking Issue #39589](https://github.com/dotnet/efcore/issues/39589) (properties)

#### Old behavior

Lazy-loading proxies (`UseLazyLoadingProxies`) require navigation getters to be `virtual`, and change-tracking proxies (`UseChangeTrackingProxies`) require the setters of navigations and of all mapped properties to be `virtual`. EF Core checked only that the accessor was `virtual`.

The proxy types are generated in a separate assembly (`DynamicProxyGenAssembly2`), so they can only override accessors that are visible to that assembly. An accessor that is `internal virtual` or `private protected virtual` passed model validation but was never overridden. No error was reported, and:

- With lazy-loading proxies, the navigation was never loaded and was always `null` (or empty).
- With change-tracking proxies, changes to the navigation or property were not detected and were not saved.

For example, with lazy-loading proxies enabled, `Profile` below was `null` after querying a `Pool`, even when a related `Profile` existed:

```csharp
public class Pool
{
    public int Id { get; set; }
    internal virtual Profile? Profile { get; set; }
}
```

And with change-tracking proxies enabled, changing `Name` below did not mark the entity as modified, so the change was never saved:

```csharp
public class Blog
{
    public virtual int Id { get; set; }
    public virtual string? Name { get; internal set; }
}
```

#### New behavior

Starting with EF Core 12, model validation throws an <xref:System.InvalidOperationException> when a proxy cannot override the accessor it needs:

- For lazy-loading proxies, the getter of each navigation must be visible to the proxy assembly.
- For change-tracking proxies, the setter of each navigation must be visible to the proxy assembly. This includes collection navigations, so `public virtual ICollection<Post> Posts { get; internal set; }` now throws.
- For change-tracking proxies, the setter of each mapped property must also be visible to the proxy assembly. This includes key properties, properties of owned types, and the mapped indexer property. Properties without a setter are not affected.

An accessor is visible if it is `public`, `protected`, or `protected internal`, or if the assembly that declares it has `[assembly: InternalsVisibleTo("DynamicProxyGenAssembly2")]`. A `private` accessor is never visible.

Members declared on abstract entity types are not validated, so the same problem can still occur silently there ([#39906](https://github.com/dotnet/efcore/issues/39906)).

The lazy-loading proxy check doesn't throw:

- For a navigation on which lazy-loading is disabled with `EnableLazyLoading(false)`.
- When `IgnoreNonVirtualNavigations` is specified. The navigation is then not proxied and is not lazy-loaded, as before.
- For a navigation of an ownership relationship, since owned entities are loaded together with their owner.
- When only the setter is not visible, since only the getter needs to be overridden. Lazy-loading proxies don't intercept navigation setters or scalar properties.

The change-tracking proxy check of setters doesn't throw:

- For an entity type that implements both `INotifyPropertyChanged` and `INotifyPropertyChanging` itself. No notification interceptors are added to its proxies, so its setters aren't overridden. An entity type that implements only one of them is validated.
- For a keyless entity type, since its entities aren't tracked.
- For a property that is never saved, because it is store-generated on both insert and update, such as a computed column or a row version.

When both kinds of proxies are used, each check applies separately. For example, `EnableLazyLoading(false)` doesn't stop the setter of that navigation from being validated for change tracking.

The change-tracking check does throw for key properties, and for collection navigations that are initialized and never reassigned, such as `public virtual ICollection<Post> Posts { get; internal set; } = new List<Post>();`. Your code probably doesn't call these setters once the entity is tracked, but EF Core can't tell that. Use one of the mitigations below.

The model is also validated when it is built at design time, so `dotnet ef migrations add` and `dotnet ef dbcontext optimize` fail with the same exception. An application that uses a compiled model that was generated before updating doesn't validate its members, and so keeps the previous behavior until the model is regenerated.

#### Why

Navigations that silently did not load, and changes that were silently not saved, were very hard to diagnose. Throwing during model validation reports the problem immediately and names the member.

#### Mitigations

Use one of the following:

- Make the accessor `public`, `protected` or `protected internal`.
- Add `[assembly: InternalsVisibleTo("DynamicProxyGenAssembly2")]` to the assembly that declares the member. This is the assembly that declares the accessor, which is not the one that declares the entity type when the member is inherited from a base type in another assembly. If the assembly is strong-named, the attribute must also specify the public key of the proxy assembly; see the Castle DynamicProxy documentation.
- Implement `INotifyPropertyChanged` and `INotifyPropertyChanging` on the entity type, if it is used with change-tracking proxies. This stops the proxy from needing to override the setters.
- If a navigation was never meant to be lazy-loaded, disable lazy-loading for it, or call `IgnoreNonVirtualNavigations`:

```csharp
optionsBuilder.UseLazyLoadingProxies(b => b.IgnoreNonVirtualNavigations());
```

```csharp
modelBuilder.Entity<Pool>().Navigation(e => e.Profile).EnableLazyLoading(false);
```

Change-tracking proxies have no per-member opt-out, so otherwise the accessors of navigations and mapped properties must be made visible.
