---
title: Breaking changes in EF Core 10 (EF10) - EF Core
description: List of breaking changes introduced in Entity Framework Core 10 (EF10)
author: SamMonoRT
ms.date: 10/09/2025
uid: core/what-is-new/ef-core-10.0/breaking-changes
---

# Breaking changes in EF Core 10 (EF10)

This page documents API and behavior changes that have the potential to break existing applications updating from EF Core 9 to EF Core 10. Make sure to review earlier breaking changes if updating from an earlier version of EF Core:

- [Breaking changes in EF Core 9](xref:core/what-is-new/ef-core-9.0/breaking-changes)
- [Breaking changes in EF Core 8](xref:core/what-is-new/ef-core-8.0/breaking-changes)
- [Breaking changes in EF Core 7](xref:core/what-is-new/ef-core-7.0/breaking-changes)
- [Breaking changes in EF Core 6](xref:core/what-is-new/ef-core-6.0/breaking-changes)

## Summary

> [!NOTE]
> If you are using Microsoft.Data.Sqlite, please see the [separate section below on Microsoft.Data.Sqlite breaking changes](#MDS-breaking-changes).

| **Breaking change**                                                                                             | **Impact** |
|:--------------------------------------------------------------------------------------------------------------- | -----------|
| [Cosmos: Single-value JSON IDs are no longer escaped](#cosmos-id-escaping)                                       | Medium     |
| [EF tools now require framework to be specified for multi-targeted projects](#ef-tools-multi-targeting)         | Medium     |
| [SQL Server: Microsoft.Data.SqlClient adds a broker dependency](#sqlclient-broker-dependency)                   | Low        |
| [Application Name is now injected into the connection string](#sqlserver-application-name)                      | Low        |
| [SQL Server json data type used by default on Azure SQL and compatibility level 170](#sqlserver-json-data-type) | Low        |
| [Parameterized collections now use multiple parameters by default](#parameterized-collections)                  | Low        |
| [ExecuteUpdateAsync now accepts a regular, non-expression lambda](#ExecuteUpdateAsync-lambda)                   | Low        |
| [Complex type column names are now uniquified](#complex-type-column-uniquification)                             | Low        |
| [Nested complex type properties use full path in column names](#nested-complex-type-column-names)               | Low        |
| [IDiscriminatorPropertySetConvention signature changed](#discriminator-convention-signature)                    | Low        |
| [IRelationalCommandDiagnosticsLogger methods add logCommandText parameter](#logger-logcommandtext)              | Low        |
| [SQL parameter names are now simplified](#simplified-parameter-names)                                           | Low        |

## Medium-impact changes

<a name="cosmos-id-escaping"></a>

### Cosmos: Single-value JSON IDs are no longer escaped

[Tracking Issue #35224](https://github.com/dotnet/efcore/issues/35224)

#### Old behavior

Previously, the Azure Cosmos DB provider escaped special characters when generating JSON `id` values, even when the ID contained only a single key value with no discriminator. The characters `|`, `/`, `\`, `?`, and `#` were escaped as `^|`, `^2F`, `^5C`, `^3F`, and `^23`, respectively.

For example, a key value of `authprovider1|8249e1402dfc` produced the generated JSON ID:

```json
{ "id": "authprovider1^|8249e1402dfc" }
```

#### New behavior

Starting with EF Core 10, JSON IDs generated from a single key value without a discriminator are no longer escaped:

```json
{ "id": "authprovider1|8249e1402dfc" }
```

Escaping is unchanged for IDs composed of multiple values, including those containing a discriminator. In EF Core 11, escaping of the illegal characters `/`, `\\`, `?`, and `#` is also removed for composite IDs, while `|` characters in key values remain escaped as the value separator; see the [EF Core 11 breaking change](xref:core/what-is-new/ef-core-11.0/breaking-changes#cosmos-no-id-escape).

Existing documents with escaped IDs are not updated automatically. Point reads, including queries optimized to point reads, now use the unescaped ID and therefore don't find these documents. An existence check followed by an insert can consequently create a second document for the same logical key. Values containing characters that Cosmos DB does not allow in IDs can now be rejected instead of being escaped.

#### Why

Escaping separators is unnecessary when an ID contains only one value. This change keeps single-value IDs consistent with the key value mapped directly to the JSON `id` property and fixes point reads for documents stored with unescaped IDs.

#### Mitigations

Before upgrading, check whether existing documents have escaped single-value IDs. If so, migrate them to the new ID format, for example using the Azure Cosmos DB SDK. Cosmos DB does not support changing an existing document's `id` in place, so create a document with the new ID and then delete the old document. If the container's partition key path is `/id`, use the old, escaped ID as the partition key when deleting the old document and the new, unescaped ID when creating the new document. Otherwise, preserve the existing partition key value and other application data, and handle any conflicts with documents already using the new ID. If key values contain characters that Cosmos DB does not allow in IDs, use a valid encoding and configure the model accordingly rather than simply removing the escaping.

EF Core 10 has no built-in compatibility switch or model-builder option to restore only the previous single-value escaping. Adding a discriminator to the ID changes its format and does not restore existing IDs without a discriminator. Replacing the internal JSON ID generation services to retain the old escaping is possible, but relies on internal APIs that can change between releases.

<a name="ef-tools-multi-targeting"></a>

### EF tools now require framework to be specified for multi-targeted projects

[Tracking Issue #37230](https://github.com/dotnet/efcore/issues/37230)

#### Old behavior

Previously, the EF tools (dotnet-ef) could be used on projects targeting multiple frameworks without specifying which framework to use.

#### New behavior

Starting with EF Core 10.0, when running EF tools on a project that targets multiple frameworks (using `<TargetFrameworks>` instead of `<TargetFramework>`), you must explicitly specify which target framework to use with the `--framework` option. Without this option, the following error will be thrown:

> The project targets multiple frameworks. Use the --framework option to specify which target framework to use.

#### Why

In EF Core 10, the tools started relying on the `ResolvePackageAssets` MSBuild task to get more accurate information about project dependencies. However, this task is not available if the project is targeting multiple target frameworks (TFMs). The solution requires users to select which framework should be used.

#### Mitigations

When running any EF tools command on a project that targets multiple frameworks, specify the target framework using the `--framework` option. For example:

```bash
dotnet ef migrations add MyMigration --framework net9.0
```

```bash
dotnet ef database update --framework net9.0
```

```bash
dotnet ef migrations script --framework net9.0
```

If your project file looks like this:

```xml
<PropertyGroup>
  <TargetFrameworks>net8.0;net9.0</TargetFrameworks>
</PropertyGroup>
```

You'll need to choose one of the frameworks (e.g., `net9.0`) when running the EF tools.

## Low-impact changes

<a name="sqlclient-broker-dependency"></a>

### SQL Server: Microsoft.Data.SqlClient adds a broker dependency

#### Old behavior

Earlier versions of Microsoft.Data.SqlClient did not depend on Microsoft.Identity.Client.Broker.

#### New behavior

Microsoft.Data.SqlClient 6.1.6 introduces a dependency on Microsoft.Identity.Client.Broker, which is required for Microsoft Entra ID authentication and can drastically increase the size of the published application when using the EF Core SQL Server provider.

#### Why

The additional dependency is introduced by Microsoft.Data.SqlClient, rather than EF Core itself.

#### Mitigations

If your application doesn't use Microsoft Entra ID authentication, explicitly reference Microsoft.Data.SqlClient 7.1.x in your project to override the version used by EF Core. Starting with version 7.0, Microsoft.Data.SqlClient no longer includes Azure/Entra ID authentication dependencies in its core package.

For details, including the additional package required for Entra ID authentication, see [Microsoft.Data.SqlClient has been updated to 7.0](xref:core/what-is-new/ef-core-11.0/breaking-changes#sqlclient-7).

<a name="sqlserver-application-name"></a>

### Application Name is now injected into the connection string

[Tracking Issue #35730](https://github.com/dotnet/efcore/issues/35730)

#### New behavior

When a connection string without an `Application Name` is passed to EF, EF now inserts an `Application Name` containing anonymous information about the EF and SqlClient versions being used. In the vast majority of cases, this doesn't impact the application in any way, but can affect behavior in some edge cases. For example, if you connect to the same database with both EF and another non-EF data access technology (e.g. Dapper, ADO.NET), SqlClient will use a different internal connection pool, as EF will now use a different, updated connection string (one where `Application Name` has been injected). If this sort of mixed access is done within a `TransactionScope`, this can cause escalation to a distributed transaction where previously none was necessary, due to the usage of two connection strings which SqlClient identifies as two distinct databases.

#### Mitigations

A mitigation is to simply define an `Application Name` in your connection string. Once one is defined, EF does not overwrite it and the original connection string is preserved exactly as-is.

<a name="sqlserver-json-data-type"></a>

### SQL Server json data type used by default on Azure SQL and compatibility level 170

[Tracking Issue #36372](https://github.com/dotnet/efcore/issues/36372)

#### Old behavior

Previously, when mapping primitive collections or owned types to JSON in the database, the SQL Server provider stored the JSON data in an `nvarchar(max)` column:

```c#
public class Blog
{
    // ...

    // Primitive collection, mapped to nvarchar(max) JSON column
    public string[] Tags { get; set; }
    // Owned entity type mapped to nvarchar(max) JSON column
    public List<Post> Posts { get; set; }
}

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Blog>().OwnsMany(b => b.Posts, b => b.ToJson());
}
```

For the above, EF previously generated the following table:

```sql
CREATE TABLE [Blogs] (
    ...
    [Tags] nvarchar(max),
    [Posts] nvarchar(max)
);
```

#### New behavior

With EF 10, if you configure EF with <xref:Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions.UseAzureSql*> ([see documentation](xref:core/providers/sql-server/index#usage-and-configuration)), or configure EF with a compatibility level of 170 or above ([see documentation](xref:core/providers/sql-server/index#compatibility-level)), EF will map to the new JSON data type instead:

```sql
CREATE TABLE [Blogs] (
    ...
    [Tags] json
    [Posts] json
);
```

Although the new JSON data type is the recommended way to store JSON data in SQL Server going forward, there may be some behavioral differences when transitioning from `nvarchar(max)`, and some specific querying forms may not be supported. For example, SQL Server does not support the DISTINCT operator over JSON arrays, and queries attempting to do so will fail.

Note that if you have an existing table and are using <xref:Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions.UseAzureSql*>, upgrading to EF 10 will cause a migration to be generated which alters all existing `nvarchar(max)` JSON columns to `json`. This alter operation is supported and should get applied seamlessly and without any issues, but is a non-trivial change to your database.

#### Why

The new JSON data type introduced by SQL Server is a superior, 1st-class way to store and interact with JSON data in the database; it notably brings significant performance improvements ([see documentation](/sql/t-sql/data-types/json-data-type)). All applications using Azure SQL Database or SQL Server 2025 are encouraged to migrate to the new JSON data type.

#### Mitigations

If you are targeting Azure SQL Database and do not wish to transition to the new JSON data type right away, you can configure EF with a compatibility level lower than 170:

```c#
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
{
    optionsBuilder.UseAzureSql("<connection string>", o => o.UseCompatibilityLevel(160));
}
```

If you're targeting on-premises SQL Server, the default compatibility level with `UseSqlServer` is currently 150 (SQL Server 2019), so the JSON data type is not used.

As an alternative, you can explicitly set the column type on specific properties to be `nvarchar(max)`:

```c#
public class Blog
{
    public string[] Tags { get; set; }
    public List<Post> Posts { get; set; }
}

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Blog>().PrimitiveCollection(b => b.Tags).HasColumnType("nvarchar(max)");
    modelBuilder.Entity<Blog>().OwnsMany(b => b.Posts, b => b.ToJson().HasColumnType("nvarchar(max)"));
    modelBuilder.Entity<Blog>().ComplexProperty(e => e.Posts, b => b.ToJson());
}
```

<a name="parameterized-collections"></a>

### Parameterized collections now use multiple parameters by default

[Tracking Issue #34346](https://github.com/dotnet/efcore/issues/34346)

#### Old behavior

In EF Core 9 and earlier, parameterized collections in LINQ queries (such as those used with `.Contains()`) were translated to SQL using a JSON array parameter by default. Consider the following query:

```c#
int[] ids = [1, 2, 3];
var blogs = await context.Blogs.Where(b => ids.Contains(b.Id)).ToListAsync();
```

On SQL Server, this generated the following SQL:

```sql
@__ids_0='[1,2,3]'

SELECT [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
WHERE [b].[Id] IN (
    SELECT [i].[value]
    FROM OPENJSON(@__ids_0) WITH ([value] int '$') AS [i]
)
```

#### New behavior

Starting with EF Core 10.0, parameterized collections are now translated using multiple scalar parameters by default:

```sql
SELECT [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
WHERE [b].[Id] IN (@ids1, @ids2, @ids3)
```

#### Why

The new default translation provides the query planner with cardinality information about the collection, which can lead to better query plans in many scenarios. The multiple parameter approach balances between plan cache efficiency (by parameterizing) and query optimization (by providing cardinality).

However, different workloads may benefit from different translation strategies depending on collection sizes, query patterns, and database characteristics.

> [!NOTE]
> While the new default translation will not cause any behavioral change or performance regression in the majority of cases, the change in how queries are translated to SQL may have adverse consequences in some scenarios.
>
> Applications that were built with EF Core 8 or 9, and rely on the performance characteristics of the JSON array parameter translation (using `OPENJSON` or similar database-specific functions) may experience performance differences when upgrading to EF Core 10. This is especially relevant for queries with large collections or specific query patterns that benefited from the previous translation strategy.
>
> If you experience performance regressions after upgrading, consider using the mitigation strategies below to revert to the previous behavior globally or for specific queries.

#### Mitigations

If you encounter issues with the new default behavior (such as performance regressions), you can configure the translation mode globally:

```c#
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder
        .UseSqlServer("<CONNECTION STRING>", 
            o => o.UseParameterizedCollectionMode(ParameterTranslationMode.Constant));
```

Available modes are:

- `ParameterTranslationMode.MultipleParameters` - The new default (multiple scalar parameters)
- `ParameterTranslationMode.Constant` - Inlines values as constants (pre-EF8 default behavior)
- `ParameterTranslationMode.Parameter` - Uses JSON array parameter (EF8-9 default)

You can also control the translation on a per-query basis:

```c#
// Use constants instead of parameters for this specific query
var blogs = await context.Blogs
    .Where(b => EF.Constant(ids).Contains(b.Id))
    .ToListAsync();

// Use a single parameter (e.g. JSON parameter with OPENJSON) instead of parameters for this specific query
var blogs = await context.Blogs
    .Where(b => EF.Parameter(ids).Contains(b.Id))
    .ToListAsync();

// Use multiple scalar parameters for this specific query. This is the default in EF 10, but is useful if the default was changed globally:
var blogs = await context.Blogs
    .Where(b => EF.MultipleParameters(ids).Contains(b.Id))
    .ToListAsync();
```

For more information about parameterized collection translation, [see the documentation](xref:core/what-is-new/ef-core-10.0/whatsnew#parameterized-collection-translation).

<a name="ExecuteUpdateAsync-lambda"></a>

### ExecuteUpdateAsync now accepts a regular, non-expression lambda

[Tracking Issue #32018](https://github.com/dotnet/efcore/issues/32018)

#### Old behavior

Previously, <xref:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.ExecuteUpdate*> accepted an expression tree argument (`Expression<Func<...>>`) for the column setters.

#### New behavior

Starting with EF Core 10.0, <xref:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.ExecuteUpdate*> now accepts a non-expression argument (`Func<...>`) for the column setters. If you were building expression trees to dynamically create the column setters argument, your code will no longer compile - but can be replaced with a much simpler alternative (see below).

#### Why

The fact that the column setters parameter was an expression tree made it quite difficult to do dynamic construction of the column setters, where some setters are only present based on some condition (see Mitigations below for an example).

#### Mitigations

Code that was building expression trees to dynamically create the column setters argument will need to be rewritten - but the result will be much simpler. For example, let's assume we want to update a Blog's Views, but conditionally also its Name. Since the setters argument was an expression tree, code such as the following needed to be written:

```c#
// Base setters - update the Views only
Expression<Func<SetPropertyCalls<Blog>, SetPropertyCalls<Blog>>> setters =
    s => s.SetProperty(b => b.Views, 8);

// Conditionally add SetProperty(b => b.Name, "foo") to setters, based on the value of nameChanged
if (nameChanged)
{
    var blogParameter = Expression.Parameter(typeof(Blog), "b");

    setters = Expression.Lambda<Func<SetPropertyCalls<Blog>, SetPropertyCalls<Blog>>>(
        Expression.Call(
            instance: setters.Body,
            methodName: nameof(SetPropertyCalls<Blog>.SetProperty),
            typeArguments: [typeof(string)],
            arguments:
            [
                Expression.Lambda<Func<Blog, string>>(Expression.Property(blogParameter, nameof(Blog.Name)), blogParameter),
                Expression.Constant("foo")
            ]),
        setters.Parameters);
}

await context.Blogs.ExecuteUpdateAsync(setters);
```

Manually creating expression trees is complicated and error-prone, and made this common scenario much more difficult than it should have been. Starting with EF 10, you can now write the following instead:

```c#
await context.Blogs.ExecuteUpdateAsync(s =>
{
    s.SetProperty(b => b.Views, 8);
    if (nameChanged)
    {
        s.SetProperty(b => b.Name, "foo");
    }
});
```

<a name="complex-type-column-uniquification"></a>

### Complex type column names are now uniquified

[Tracking Issue #4970](https://github.com/dotnet/EntityFramework.Docs/issues/4970)

#### Old behavior

Previously, when mapping complex types to table columns, if multiple properties in different complex types had the same column name, they would silently share the same column.

#### New behavior

Starting with EF Core 10.0, complex type column names are uniquified by appending a number at the end if another column with the same name exists on the table.

#### Why

This prevents data corruption that could occur when multiple properties are unintentionally mapped to the same column.

#### Mitigations

If you need multiple properties to share the same column, configure them explicitly using <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.ComplexPropertyBuilder.Property*> and <xref:Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasColumnName*>:

```c#
modelBuilder.Entity<Customer>(b =>
{
    b.ComplexProperty(c => c.ShippingAddress, p => p.Property(a => a.Street).HasColumnName("Street"));
    b.ComplexProperty(c => c.BillingAddress, p => p.Property(a => a.Street).HasColumnName("Street"));
});
```

<a name="nested-complex-type-column-names"></a>

### Nested complex type properties use full path in column names

#### Old behavior

Previously, properties on nested complex types were mapped to columns using just the declaring type name. For example, `EntityType.Complex.NestedComplex.Property` was mapped to column `NestedComplex_Property`.

#### New behavior

Starting with EF Core 10.0, properties on nested complex types use the full path to the property as part of the column name. For example, `EntityType.Complex.NestedComplex.Property` is now mapped to column `Complex_NestedComplex_Property`.

#### Why

This provides better column name uniqueness and makes it clearer which property maps to which column.

#### Mitigations

If you need to maintain the old column names, configure them explicitly using <xref:Microsoft.EntityFrameworkCore.Metadata.Builders.ComplexPropertyBuilder.Property*> and <xref:Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions.HasColumnName*>:

```c#
modelBuilder.Entity<EntityType>()
    .ComplexProperty(e => e.Complex)
    .ComplexProperty(o => o.NestedComplex)
    .Property(c => c.Property)
    .HasColumnName("NestedComplex_Property");
```

<a name="discriminator-convention-signature"></a>

### IDiscriminatorPropertySetConvention signature changed

#### Old behavior

Previously, `IDiscriminatorPropertySetConvention.ProcessDiscriminatorPropertySet` took `IConventionEntityTypeBuilder` as a parameter.

#### New behavior

Starting with EF Core 10.0, the method signature changed to take `IConventionTypeBaseBuilder` instead of `IConventionEntityTypeBuilder`.

#### Why

This change allows the convention to work with both entity types and complex types.

#### Mitigations

Update your custom convention implementations to use the new signature:

```c#
public virtual void ProcessDiscriminatorPropertySet(
    IConventionTypeBaseBuilder typeBaseBuilder, // Changed from IConventionEntityTypeBuilder
    string name,
    Type type,
    MemberInfo memberInfo,
    IConventionContext<IConventionProperty> context)
```

<a name="logger-logcommandtext"></a>

### IRelationalCommandDiagnosticsLogger methods add logCommandText parameter

[Tracking Issue #35757](https://github.com/dotnet/efcore/issues/35757)

#### Old behavior

Previously, methods on `IRelationalCommandDiagnosticsLogger` such as `CommandReaderExecuting`, `CommandReaderExecuted`, `CommandScalarExecuting`, and others accepted a `command` parameter representing the database command being executed.

#### New behavior

Starting with EF Core 10.0, these methods now require an additional `logCommandText` parameter. This parameter contains the SQL command text that will be logged, which may have sensitive data redacted when <xref:Microsoft.EntityFrameworkCore.DbContextOptionsBuilder.EnableSensitiveDataLogging*> is not enabled.

#### Why

This change supports the new feature to [redact inlined constants from logging by default](xref:core/what-is-new/ef-core-10.0/whatsnew#redact-inlined-constants-from-logging-by-default). When EF inlines parameter values into SQL (e.g., when using `EF.Constant()`), those values are now redacted from logs unless sensitive data logging is explicitly enabled. The `logCommandText` parameter provides the redacted SQL for logging purposes, while the `command` parameter contains the actual SQL that gets executed.

#### Mitigations

If you have a custom implementation of `IRelationalCommandDiagnosticsLogger`, you'll need to update your method signatures to include the new `logCommandText` parameter. For example:

```c#
public InterceptionResult<DbDataReader> CommandReaderExecuting(
    IRelationalConnection connection,
    DbCommand command,
    DbContext context,
    Guid commandId,
    Guid connectionId,
    DateTimeOffset startTime,
    string logCommandText) // New parameter
{
    // Use logCommandText for logging purposes
    // Use command for execution-related logic
}
```

The `logCommandText` parameter contains the SQL to be logged (with inlined constants potentially redacted), while `command.CommandText` contains the actual SQL that will be executed against the database.

<a name="simplified-parameter-names"></a>

### SQL parameter names are now simplified

[Tracking Issue #35196](https://github.com/dotnet/efcore/issues/35196)

#### Old behavior

Previously, EF generated SQL parameter names with a `__` prefix and a trailing counter. For example, a query referencing a `city` variable produced a parameter named `@__city_0`:

```sql
@__city_0='London'

SELECT [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
WHERE [b].[City] = @__city_0
```

#### New behavior

Starting with EF Core 10.0, parameter names are simplified to match the originating variable or member name, and a numeric suffix is only added when needed to make a name unique. The same query now produces a parameter named `@city`:

```sql
@city='London'

SELECT [b].[Id], [b].[Name]
FROM [Blogs] AS [b]
WHERE [b].[City] = @city
```

#### Why

The previous `__` prefix and unconditional counter made the generated SQL harder to read in logs, query plans, and diagnostic output. The simplified names more closely resemble SQL that a developer would write by hand and make it easier to correlate parameters with the variables in your code.

#### Mitigations

This change is transparent for most applications, since EF manages parameter names internally and the executed queries are functionally identical. However, code that depends on the exact parameter names in the generated SQL - such as snapshot tests comparing SQL text, or interceptors and loggers that parse `DbCommand.CommandText` or inspect `DbParameter.ParameterName` - needs to be updated to account for the new names.

Since parameter names are part of the generated SQL text, upgrading may also cause almost all cached query plans to be recompiled on the database server. Large systems should account for a temporary compilation spike immediately after deployment while those plans are rebuilt.

<a name="MDS-breaking-changes"></a>

## Microsoft.Data.Sqlite breaking changes

### Summary

| **Breaking change**                                                                                       | **Impact** |
|:----------------------------------------------------------------------------------------------------------|------------|
| [Using GetDateTimeOffset without an offset now assumes UTC](#DateTimeOffset-read)                         | High       |
| [Writing DateTimeOffset into REAL column now writes in UTC](#DateTimeOffset-write)                        | High       |
| [Using GetDateTime with an offset now returns value in UTC](#DateTime-read)                               | High       |

### High-impact changes

<a name="DateTimeOffset-read"></a>

#### Using GetDateTimeOffset without an offset now assumes UTC

[Tracking Issue #36195](https://github.com/dotnet/efcore/issues/36195)

##### Old behavior

Previously, when using `GetDateTimeOffset` on a textual timestamp that did not have an offset (e.g., `2014-04-15 10:47:16`), Microsoft.Data.Sqlite would assume the value was in the local time zone. I.e. the value was parsed as `2014-04-15 10:47:16+02:00` (assuming local time zone was UTC+2).

##### New behavior

Starting with Microsoft.Data.Sqlite 10.0, when using `GetDateTimeOffset` on a textual timestamp that does not have an offset, Microsoft.Data.Sqlite will assume the value is in UTC.

##### Why

This is to align with SQLite's behavior where timestamps without an offset are treated as UTC.

##### Mitigations

Code should be adjusted accordingly.

As a last/temporary resort, you can revert to previous behavior by setting `Microsoft.Data.Sqlite.Pre10TimeZoneHandling` AppContext switch to `true`, see [AppContext for library consumers](/dotnet/api/system.appcontext#ForConsumers) for more details.

```C#
AppContext.SetSwitch("Microsoft.Data.Sqlite.Pre10TimeZoneHandling", isEnabled: true);
```

<a name="DateTimeOffset-write"></a>

#### Writing DateTimeOffset into REAL column now writes in UTC

[Tracking Issue #36195](https://github.com/dotnet/efcore/issues/36195)

##### Old behavior

Previously, when writing a `DateTimeOffset` value into a REAL column, Microsoft.Data.Sqlite would write the value without taking the offset into account.

##### New behavior

Starting with Microsoft.Data.Sqlite 10.0, when writing a `DateTimeOffset` value into a REAL column, Microsoft.Data.Sqlite will convert the value to UTC before doing the conversions and writing it.

##### Why

The value written was incorrect, not aligning with SQLite's behavior where REAL timestamps are asummed to be UTC.

##### Mitigations

Code should be adjusted accordingly.

As a last/temporary resort, you can revert to previous behavior by setting `Microsoft.Data.Sqlite.Pre10TimeZoneHandling` AppContext switch to `true`, see [AppContext for library consumers](/dotnet/api/system.appcontext#ForConsumers) for more details.

```C#
AppContext.SetSwitch("Microsoft.Data.Sqlite.Pre10TimeZoneHandling", isEnabled: true);
```

<a name="DateTime-read"></a>

#### Using GetDateTime with an offset now returns value in UTC

[Tracking Issue #36195](https://github.com/dotnet/efcore/issues/36195)

##### Old behavior

Previously, when using `GetDateTime` on a textual timestamp that had an offset (e.g., `2014-04-15 10:47:16+02:00`), Microsoft.Data.Sqlite would return the value with `DateTimeKind.Local` (even if the offset was not local). The time was parsed correctly taking the offset into account.

##### New behavior

Starting with Microsoft.Data.Sqlite 10.0, when using `GetDateTime` on a textual timestamp that has an offset, Microsoft.Data.Sqlite will convert the value to UTC and return it with `DateTimeKind.Utc`.

##### Why

Even though the time was parsed correctly it was dependent on the machine-configured local time zone, which could lead to unexpected results.

##### Mitigations

Code should be adjusted accordingly.

As a last/temporary resort, you can revert to previous behavior by setting `Microsoft.Data.Sqlite.Pre10TimeZoneHandling` AppContext switch to `true`, see [AppContext for library consumers](/dotnet/api/system.appcontext#ForConsumers) for more details.

```C#
AppContext.SetSwitch("Microsoft.Data.Sqlite.Pre10TimeZoneHandling", isEnabled: true);
```
