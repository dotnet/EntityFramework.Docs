---
title: Entity Framework Core tools reference - EF Core
description: Reference guide for the Entity Framework Core CLI tool and the Visual Studio Package Manager Console
author: SamMonoRT
ms.date: 12/10/2026
uid: core/cli/index
---

# Entity Framework Core tools reference

The Entity Framework Core tools help with design-time development tasks. They're primarily used to manage Migrations and to scaffold a `DbContext` and entity types by reverse engineering the schema of a database.

EF Core provides two sets of tools for these tasks:

* The [EF Core Package Manager Console tools](xref:core/cli/powershell) run in the [Package Manager Console](/nuget/tools/package-manager-console) in Visual Studio. We recommend using these tools if you are developing in Visual Studio as they provide a more integrated experience.

* The [EF Core .NET command-line interface (CLI) tools](xref:core/cli/dotnet) are an extension to the cross-platform [.NET CLI tools](/dotnet/core/tools/). These tools work with .NET SDK projects and, starting with EF Core 11, [C# file-based apps](xref:core/cli/dotnet#file-based-apps).

## Next steps

* [EF Core Package Manager Console tools reference](xref:core/cli/powershell)
* [EF Core .NET CLI tools reference](xref:core/cli/dotnet)
