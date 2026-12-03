---
title: Breaking changes in EF Core 12 (EF12) - EF Core
description: List of breaking changes introduced in Entity Framework Core 12 (EF12)
author: ajcvickers
ms.date: 11/16/2026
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
| [Proxies now throw for members whose accessors they cannot override](#proxy-member-visibility)                           | Low        |

## Low-impact changes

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

The exception is not thrown:

- For a navigation on which lazy-loading is disabled with `EnableLazyLoading(false)`.
- For lazy-loading proxies when `IgnoreNonVirtualNavigations` is specified. The navigation is then not proxied and is not lazy-loaded, as before.
- For lazy-loading proxies when only the setter is not visible. Only the getter needs to be overridden, and lazy-loading proxies do not intercept properties.
- For the setters of an entity type that implements both `INotifyPropertyChanged` and `INotifyPropertyChanging` itself. No notification interceptors are added to its proxies, so its setters aren't overridden. An entity type that implements only one of them is validated.
- For the setters of a keyless entity type, since its entities aren't tracked.
- For the setter of a property that is never saved, because it is store-generated on both insert and update, such as a computed column or a row version.

The exception is thrown in these cases too, although the setter is probably not called by your code once the entity is tracked, because EF Core can't tell that: key properties, and collection navigations that are initialized and never reassigned, such as `public virtual ICollection<Post> Posts { get; internal set; } = new List<Post>();`. Use one of the mitigations below.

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
