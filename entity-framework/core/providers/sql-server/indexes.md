---
title: Microsoft SQL Server Database Provider - Indexes - EF Core
description: Index features specific to the Entity Framework Core SQL Server provider
author: SamMonoRT
ms.date: 12/10/2026
uid: core/providers/sql-server/indexes
---
# Index features specific to the Entity Framework Core SQL Server provider

This page details index configuration options that are specific to the SQL Server provider.

## Clustering

Clustered indexes sort and store the data rows in the table or view based on their key values. Creating the right clustered index for your table can significantly improve the speed of your queries, as data is already laid out in the optimal order. There can be only one clustered index per table, because the data rows themselves can be stored in only one order. For more information, see [the SQL Server documentation on clustered and non-clustered indexes](/sql/relational-databases/indexes/clustered-and-nonclustered-indexes-described).

By default, the primary key column of a table is implicitly backed by a clustered index, and all other indexes are non-clustered.

You can configure an index or key to be clustered as follows:

[!code-csharp[ClusteredIndex](../../../../samples/core/SqlServer/Indexes/ClusteredIndexContext.cs?name=ClusteredIndex)]

> [!NOTE]
> SQL Server only supports one clustered index per table, and the primary key is by default clustered. If you'd like to have a clustered index on a non-key column, you must explicitly make your key non-clustered.

## Fill factor

The index fill-factor option is provided for fine-tuning index data storage and performance. For more information, see [the SQL Server documentation on fill factor](/sql/relational-databases/indexes/specify-fill-factor-for-an-index).

You can configure an index's fill factor as follows:

[!code-csharp[IndexFillFactor](../../../../samples/core/SqlServer/Indexes/IndexFillFactorContext.cs?name=IndexFillFactor)]

## Online creation

The ONLINE option allows concurrent user access to the underlying table or clustered index data and any associated nonclustered indexes during index creation, so that users can continue to update and query the underlying data. When you perform data definition language (DDL) operations offline, such as building or rebuilding a clustered index; these operations hold exclusive locks on the underlying data and associated indexes. For more information, see [the SQL Server documentation on the ONLINE index option](/sql/relational-databases/indexes/perform-index-operations-online).

You can configure an index with the ONLINE option as follows:

[!code-csharp[IndexOnline](../../../../samples/core/SqlServer/Indexes/IndexOnlineContext.cs?name=IndexOnline)]

## Changing an index

> [!NOTE]
> Rebuilding changed indexes with `DROP_EXISTING` was added in EF Core 11.

When you change an existing index in your model - for example by changing its columns, uniqueness, filter, sort order or fill factor - migrations need to recreate the index in the database. Starting with EF Core 11, instead of dropping the index and then creating it again, EF rebuilds it with a single `CREATE INDEX` statement using the [`DROP_EXISTING`](/sql/t-sql/statements/create-index-transact-sql#drop_existing---on--off-) option.

For example, given the following index:

[!code-csharp[IndexBefore](../../../../samples/core/SqlServer/Indexes/ChangingIndexSample.cs?name=IndexBefore)]

Changing it to include an additional column:

[!code-csharp[IndexAfter](../../../../samples/core/SqlServer/Indexes/ChangingIndexSample.cs?name=IndexAfter)]

... generates the following migration SQL:

```sql
CREATE INDEX [IX_Products_Name] ON [Products] ([Name], [Category]) WITH (DROP_EXISTING = ON);
```

EF falls back to separate `DROP INDEX` and `CREATE INDEX` statements in the following cases:

* When other operations must run between dropping and recreating the index. For example, SQL Server doesn't allow altering a column that's part of an index, so changing such a column (e.g. its maximum length) drops the index, alters the column, and then creates the index again:

  ```sql
  DROP INDEX [IX_Products_Name] ON [Products];
  ...
  ALTER TABLE [Products] ALTER COLUMN [Category] nvarchar(200) NULL;
  CREATE INDEX [IX_Products_Name] ON [Products] ([Name], [Category]);
  ```

* For full-text indexes, vector indexes, and indexes on memory-optimized tables.

Note that renaming an index is performed with `sp_rename` and doesn't recreate the index.
