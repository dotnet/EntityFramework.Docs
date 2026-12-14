---
title: Saving Data - Azure Cosmos DB Provider - EF Core
description: Saving data with the Azure Cosmos DB EF Core Provider
author: SamMonoRT
ms.date: 12/10/2026
uid: core/providers/cosmos/saving
---
# Saving Data with the EF Core Azure Cosmos DB Provider

## Saving basics

Saving data with the Azure Cosmos DB provider works in a similar fashion to other providers. You add, modify or remove entities, and then call <xref:Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync*> to persist those changes to the database. For more information on the basics of saving, see [Saving data](xref:core/saving/index).

## Transactionality and transactional batches

> [!NOTE]
> Support for transactional batches was added in EF Core 11.

Azure Cosmos DB provides limited support for atomic transactions; this is a common limitation of document databases, where the focus is on scalability and availability rather than strict transactional semantics. Azure Cosmos DB does support [transactional batches](/azure/cosmos-db/transactional-batch), which allow operations to be executed together as a batch within a single partition (see additional limitations below). Atomicity is guaranteed within a single batch: if any operation fails, the entire batch is rolled back and none of its changes are applied. However, once a batch is written, it cannot be rolled back or deferred, and atomicity cannot be enforced across multiple batches. Transactional batches also provide a performance benefit, as multiple documents can be updated in a single roundtrip, rather than performing a roundtrip for each update.

Starting with EF 11, the EF Core Azure Cosmos DB provider leverages transactional batches by default whenever possible, providing a best-effort approximation of atomicity (and optimal performance) when saving changes. The batching behavior can be controlled by the <xref:Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.AutoTransactionBehavior?displayProperty=nameWithType> property, allowing developers to trade off between performance, consistency guarantees, and failure behavior depending on the application’s needs.

* <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.WhenNeeded> (default) – EF automatically groups operations into transactional batches, which are executed sequentially. If saving fails, any previously successful batches remain committed.
* <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.Never> – Transactional batches aren't used, and each operation is performed individually. Unless [bulk execution](#bulk-execution) is enabled, the operations are executed sequentially, in the order they were tracked; this can be slower, especially for large numbers of changes. This was the behavior prior to version 11.
* <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.Always> – Requires that all operations can be executed as a single transaction batch; if any operation cannot be included in a batch (see [Limitations](#limitations)), an exception is thrown. This allows you to guarantee full atomicity (and a single roundtrip) when executing `SaveChangesAsync`, but it is then up to you to manually ensure that all operations can be performed in a transactional batch.

Here is an example of using <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.Always>, which causes `SaveChangesAsync` to fail because too many operations are attempted:

<!--
await using var context = new BlogsContext();
context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;

// 101 entries exceed the transactional batch item limit of 100.
context.AddRange(Enumerable.Range(100, 101).Select(i => new Post { Id = i, BlogId = "blog2", Title = $"Post {i}" }));

try
{
    await context.SaveChangesAsync();
}
catch (InvalidOperationException e)
{
    // The changes can't be saved in a single transactional batch, so nothing is saved.
    Console.WriteLine(e.Message);
}
-->
[!code-csharp[AutoTransactionBehaviorAlways](../../../../samples/core/Cosmos/Saving/SavingSample.cs?name=AutoTransactionBehaviorAlways)]

### Limitations

* Transactional batches can only be performed within a single partition.
* Transactional batches can contain only up to 100 operations, and cannot surpass 2MB of data in total.
* Azure Cosmos DB does not allow document writes with [pre- or post-triggers](/azure/cosmos-db/stored-procedures-triggers-udfs#triggers) to be part of a transactional batch. Because of this, any entities configured with triggers are executed separately and before any transactional batches. This can affect ordering and consistency in mixed scenarios.

### Retries on transient failures

Starting with EF Core 11, the Azure Cosmos DB provider can retry transient failures, such as an HTTP 408 timeout, while fetching a query results page or executing transactional batches.

With the default <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.WhenNeeded> setting in EF Core 11.0.0, the execution strategy can retry the entire save operation, not just the batch that failed. It can resend a batch even after Azure Cosmos DB acknowledged it, which can cause conflicts on inserts. Use <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.Always> if all writes in a save operation must be atomic. Even with a single batch, a timeout can leave its outcome unknown.

## Bulk execution

> [!NOTE]
> Bulk execution was added in EF Core 11.

Prior to version 11, the Azure Cosmos DB provider executed document operations sequentially when calling `SaveChangesAsync`; when saving a large number of entities, this was slow as each operation waits for the previous one to complete before starting. Version 11 enables [transactional batches](#transactionality-and-transactional-batches), which allow operations to be batched together for better performance. However, transactional batches can only be used against a single partition, and have various limitations (see the documentation above).

An alternative approach is to use Azure Cosmos DB _bulk execution_, which allows multiple document operations to be executed in parallel and across DbContext instances, significantly improving throughput when saving many entities at once. This is especially useful for data loading scenarios, batch operations, or any situation where you need to save many entities. Bulk execution can however increase the latency of individual operations, so it's recommended only for high-throughput scenarios that aren't latency-sensitive.

To allow bulk execution, configure your context using the <xref:Microsoft.EntityFrameworkCore.Infrastructure.CosmosDbContextOptionsBuilder.BulkExecutionAllowed*> option:

<!--
optionsBuilder.UseCosmos(
    ConnectionString,
    databaseName: "SavingDB",
    options => options.BulkExecutionAllowed());
-->
[!code-csharp[BulkExecutionAllowed](../../../../samples/core/Cosmos/Saving/SavingSample.cs?name=BulkExecutionAllowed)]

Transactional batches can't be executed in bulk mode, so operations which EF groups into a transactional batch don't benefit from bulk execution. To use bulk execution, set <xref:Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.AutoTransactionBehavior?displayProperty=nameWithType> to <xref:Microsoft.EntityFrameworkCore.AutoTransactionBehavior.Never>:

<!--
await using (var context = new BulkContext(log))
{
    // Transactional batches can't be executed in bulk, so disable batching for this context.
    context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;

    context.AddRange(Enumerable.Range(1000, 50).Select(i => new Post { Id = i, BlogId = $"blog{i % 10}", Title = $"Post {i}" }));
    await context.SaveChangesAsync();
}
-->
[!code-csharp[BulkExecutionNever](../../../../samples/core/Cosmos/Saving/SavingSample.cs?name=BulkExecutionNever)]

If bulk execution is allowed but `AutoTransactionBehavior` isn't set to `Never`, `SaveChangesAsync` throws by default, since the <xref:Microsoft.EntityFrameworkCore.Diagnostics.CosmosEventId.BulkExecutionWithTransactionalBatch?displayProperty=nameWithType> warning is configured to be thrown as an error. If you do intend to use transactional batches in such a context, ignore the warning by calling `ConfigureWarnings(w => w.Ignore(CosmosEventId.BulkExecutionWithTransactionalBatch))` on your <xref:Microsoft.EntityFrameworkCore.DbContextOptionsBuilder>.

With bulk execution, individual document write operations are executed in parallel rather than sequentially. This can provide significant performance improvements when saving multiple entities, especially in scenarios involving hundreds or thousands of documents. However, make sure to understand [the caveats](https://devblogs.microsoft.com/cosmosdb/introducing-bulk-support-in-the-net-sdk/#what-are-the-caveats) before enabling this; in particular, parallel writes consume more request units at the same time, and may cause requests to be throttled (HTTP status code 429). Note that the behavior of `SaveChangesAsync` remains the same from an API perspective; it's only the internal execution that changes to take advantage of Azure Cosmos DB's bulk capabilities.
For more information on bulk execution in Azure Cosmos DB, see the following Azure documentation:

* [Introducing bulk support in the .NET SDK](https://devblogs.microsoft.com/cosmosdb/introducing-bulk-support-in-the-net-sdk/)
* [Bulk updates with optimistic concurrency control](https://devblogs.microsoft.com/cosmosdb/bulk-updates-with-optimistic-concurrency-control/)

## Session token management

> [!NOTE]
> Session token management was added in EF Core 11.

Azure Cosmos DB uses [session tokens](/azure/cosmos-db/consistency-levels#session-consistency) to track read-your-writes consistency within a session. When using session consistency (the default), each read or write operation returns a session token that can be used in subsequent requests to ensure that the requesting client reads its own writes.

By default, the Azure Cosmos DB .NET SDK manages session tokens automatically within a single `CosmosClient` instance. However, in some scenarios you may need to manage session tokens manually:

* When your application uses a round-robin load balancer that doesn't maintain session affinity between HTTP requests
* When session tokens need to be persisted and restored across application restarts
* When session tokens need to be shared between different `DbContext` instances or application processes

### Configuring session token management mode

To enable manual session token management, configure <xref:Microsoft.EntityFrameworkCore.Infrastructure.CosmosDbContextOptionsBuilder.SessionTokenManagementMode*> when setting up your context:

<!--
optionsBuilder.UseCosmos(
    ConnectionString,
    databaseName: "SavingDB",
    options => options.SessionTokenManagementMode(SessionTokenManagementMode.SemiAutomatic));
-->
[!code-csharp[SessionTokenManagementMode](../../../../samples/core/Cosmos/Saving/SavingSample.cs?name=SessionTokenManagementMode)]

The following <xref:Microsoft.EntityFrameworkCore.Cosmos.Infrastructure.SessionTokenManagementMode> values are available:

Mode               | Description
-------------------|------------
`FullyAutomatic`   | The default mode. Uses the underlying Cosmos DB SDK automatic session token management; EF doesn't track session tokens. `GetSessionTokens` and `UseSessionTokens` methods will throw when invoked.
`SemiAutomatic`    | Allows overwriting the SDK's automatic session token management via `UseSessionTokens`. If `UseSessionTokens` has not been called for a container, the SDK's automatic management is used. EF tracks session tokens which can be retrieved via `GetSessionTokens`.
`Manual`           | Fully replaces SDK automatic session token management. Only session tokens specified via `UseSessionTokens` are used; if `UseSessionTokens` has not been called for a container, no session token is used. EF tracks session tokens which can be retrieved via `GetSessionTokens`.
`EnforcedManual`   | Same as `Manual`, but throws an exception if `UseSessionTokens` wasn't called for the container before executing a read on it.

### Retrieving session tokens

After performing read or write operations, you can retrieve the session tokens tracked by EF using <xref:Microsoft.EntityFrameworkCore.CosmosDatabaseFacadeExtensions.GetSessionToken*> and <xref:Microsoft.EntityFrameworkCore.CosmosDatabaseFacadeExtensions.GetSessionTokens*>. The singular methods operate on the default container, configured via <xref:Microsoft.EntityFrameworkCore.CosmosModelBuilderExtensions.HasDefaultContainer*>, while the plural methods use dictionaries keyed by container name:

```csharp
// Get the session token for the default container
string? sessionToken = context.Database.GetSessionToken();

// Get session tokens for all containers
IReadOnlyDictionary<string, string?> allTokens = context.Database.GetSessionTokens();
```

### Setting session tokens

Before performing read operations, you can set session tokens to ensure you read your own writes:

```csharp
// Set the session token for the default container
context.Database.UseSessionToken(sessionToken);

// Set session tokens for all containers
context.Database.UseSessionTokens(sessionTokens);
```

### Appending session tokens

You can also append session tokens to the existing ones. This is useful when you have session tokens from multiple sources and want to combine them:

```csharp
// Append a session token for the default container
context.Database.AppendSessionToken(sessionToken);

// Append session tokens for the specified containers
context.Database.AppendSessionTokens(sessionTokens);
```

### Example: Session token management in a load-balanced web application

The following example demonstrates how to manage session tokens in a web application with multiple instances behind a round-robin load balancer:

```csharp
// After writing data, retrieve and store the session token (e.g., in a cookie or header)
public async Task<IActionResult> CreateDocument(DocumentDto dto)
{
    await using var context = new MyCosmosContext();

    var document = new Document { Name = dto.Name };
    context.Documents.Add(document);
    await context.SaveChangesAsync();

    // Retrieve the session token to return to the client
    var sessionToken = context.Database.GetSessionToken();

    // Store in response header for the client to send back in subsequent requests
    Response.Headers["x-cosmos-session-token"] = sessionToken;

    return Ok(document.Id);
}

// Before reading data, apply the session token from the client
public async Task<IActionResult> GetDocument(int id)
{
    await using var context = new MyCosmosContext();

    // Get the session token from the request header
    if (Request.Headers.TryGetValue("x-cosmos-session-token", out var sessionToken))
    {
        context.Database.UseSessionToken(sessionToken!);
    }

    var document = await context.Documents.FindAsync(id);
    return document is not null ? Ok(document) : NotFound();
}
```

> [!WARNING]
> Manual session token management can break session consistency when not handled properly. Only use manual mode when you have a specific need, such as running behind a load balancer without session affinity. For more information, see [Utilize session tokens](/azure/cosmos-db/nosql/how-to-manage-consistency?tabs=portal%2Cdotnetv2%2Capi-async#utilize-session-tokens) in the Azure Cosmos DB documentation.
