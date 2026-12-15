---
title: SQLite Database Provider - EF Core
description: Information on the Entity Framework Core SQLite database provider
author: SamMonoRT
ms.date: 12/14/2026
uid: core/providers/sqlite/index
---
# SQLite EF Core Database Provider

This database provider allows Entity Framework Core to be used with SQLite. The provider is maintained as part of the [Entity Framework Core project](https://github.com/dotnet/efcore).

## Install

Install the [Microsoft.EntityFrameworkCore.Sqlite NuGet package](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Sqlite/).

### [.NET CLI](#tab/dotnet-core-cli)

```dotnetcli
dotnet add package Microsoft.EntityFrameworkCore.Sqlite
```

### [Visual Studio](#tab/vs)

```powershell
Install-Package Microsoft.EntityFrameworkCore.Sqlite
```

***

## Supported Database Engines

* SQLite (3.46.1 onwards)

## Half-precision floating-point values

Starting with EF Core 11, the SQLite provider supports <xref:System.Half> properties. `Half` values are stored in `REAL` columns and can be used in queries, as well as in complex types mapped to JSON columns:

<!--
public class Reading
{
    public int Id { get; set; }
    public required string Sensor { get; set; }
    public TimeOnly RecordedAt { get; set; }
    public bool RequiresReview { get; set; }
    public Half Temperature { get; set; }
    public required Calibration Calibration { get; set; }
}

public class Calibration
{
    public Half Offset { get; set; }
}
-->
[!code-csharp[Reading](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=Reading)]

<!--
context.Add(
    new Reading
    {
        Sensor = "Greenhouse",
        RecordedAt = new TimeOnly(15, 20, 30),
        RequiresReview = true,
        Temperature = (Half)21.5,
        Calibration = new Calibration { Offset = (Half)(-0.25) }
    });
context.Add(
    new Reading
    {
        Sensor = "Cellar",
        RecordedAt = new TimeOnly(9, 0),
        Temperature = (Half)12.25,
        Calibration = new Calibration { Offset = (Half)0.5 }
    });
await context.SaveChangesAsync();
context.ChangeTracker.Clear();

var warmReadings = await context.Readings
    .Where(r => r.Temperature > (Half)20)
    .ToListAsync();
-->
[!code-csharp[HalfRoundTrip](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=HalfRoundTrip)]

The query is translated to the following SQL:

```sql
SELECT "r"."Id", "r"."RecordedAt", "r"."RequiresReview", "r"."Sensor", "r"."Temperature", "r"."Calibration"
FROM "Readings" AS "r"
WHERE "r"."Temperature" > 20
```

Microsoft.Data.Sqlite also supports binding `Half` parameter values and reading `Half` values with <xref:System.Data.Common.DbDataReader.GetFieldValue*>.

## Partial indexes for Boolean filters

Suppose only a small fraction of sensor readings require review, and you frequently query those readings in time order.

<!--
var readingsToReview = await context.Readings
    .Where(r => r.RequiresReview)
    .OrderBy(r => r.RecordedAt)
    .ToListAsync();
-->
[!code-csharp[PartialIndexQuery](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=PartialIndexQuery)]

EF Core translates the Boolean filter to `WHERE "r"."RequiresReview"`. To create a [partial index](https://www.sqlite.org/partialindex.html), configure an [index filter](xref:core/modeling/indexes#index-filter) in `OnModelCreating` that matches this predicate. Use the database column name in the filter.

<!--
modelBuilder.Entity<Reading>()
    .HasIndex(r => r.RecordedAt)
    .HasFilter("\"RequiresReview\"");
-->
[!code-csharp[PartialIndex](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=PartialIndex)]

The index contains only readings that require review, ordered by `RecordedAt`. SQLite can scan this smaller index and avoid a separate sort. A filter such as `"RequiresReview" = 1` may prevent SQLite from matching the index to the generated predicate.

## Limitations

See [SQLite Limitations](xref:core/providers/sqlite/limitations) for some important limitations of the SQLite provider.
