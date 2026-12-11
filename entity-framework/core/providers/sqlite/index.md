---
title: SQLite Database Provider - EF Core
description: Information on the Entity Framework Core SQLite database provider
author: SamMonoRT
ms.date: 12/10/2026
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

[!code-csharp[Reading](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=Reading)]

[!code-csharp[HalfRoundTrip](../../../../samples/core/Sqlite/TypesAndFunctions/Program.cs?name=HalfRoundTrip)]

The query is translated to the following SQL:

```sql
SELECT "r"."Id", "r"."RecordedAt", "r"."Sensor", "r"."Temperature", "r"."Calibration"
FROM "Readings" AS "r"
WHERE "r"."Temperature" > 20
```

Microsoft.Data.Sqlite also supports binding `Half` parameter values and reading `Half` values with <xref:System.Data.Common.DbDataReader.GetFieldValue*>.

## Limitations

See [SQLite Limitations](xref:core/providers/sqlite/limitations) for some important limitations of the SQLite provider.
