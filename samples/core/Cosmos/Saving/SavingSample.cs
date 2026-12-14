using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Cosmos.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Cosmos.Saving;

public static class SavingSample
{
    public static async Task Run()
    {
        Console.WriteLine();
        Console.WriteLine("Saving data:");
        Console.WriteLine();

        await using (var context = new BlogsContext())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
        }

        await TransactionalBatches();
        await AlwaysTransactional();
        await BulkExecution();
        await SessionTokens();
    }

    private static async Task TransactionalBatches()
    {
        var log = new EventLog();
        await using (var context = new BlogsContext(log))
        {
            // Posts in the same partition are saved together in a single transactional batch by default.
            context.AddRange(
                new Post { Id = 1, BlogId = "blog1", Title = "First" },
                new Post { Id = 2, BlogId = "blog1", Title = "Second" },
                new Post { Id = 3, BlogId = "blog1", Title = "Third" });

            await context.SaveChangesAsync();
        }

        Check(log.Count(CosmosEventId.ExecutedTransactionalBatch) == 1, "Expected a single transactional batch.");
        Check(log.Count(CosmosEventId.ExecutedCreateItem) == 0, "Expected no individual creates.");

        await using (var context = new BlogsContext())
        {
            Check(await context.Posts.CountAsync() == 3, "Expected three posts.");
        }

        Console.WriteLine($"{nameof(AutoTransactionBehavior.WhenNeeded)}: 3 posts saved in 1 transactional batch.");
    }

    private static async Task AlwaysTransactional()
    {
        #region AutoTransactionBehaviorAlways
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
        #endregion

        await using var verifyContext = new BlogsContext();
        Check(await verifyContext.Posts.CountAsync(p => p.BlogId == "blog2") == 0, "Expected no posts to be saved.");
        Console.WriteLine("Always: 101 posts rejected, nothing saved.");
    }

    private static async Task BulkExecution()
    {
        var log = new EventLog();

        #region BulkExecutionNever
        await using (var context = new BulkContext(log))
        {
            // Transactional batches can't be executed in bulk, so disable batching for this context.
            context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;

            context.AddRange(Enumerable.Range(1000, 50).Select(i => new Post { Id = i, BlogId = $"blog{i % 10}", Title = $"Post {i}" }));
            await context.SaveChangesAsync();
        }
        #endregion

        Check(log.Count(CosmosEventId.ExecutedTransactionalBatch) == 0, "Expected no transactional batches.");
        Check(log.Count(CosmosEventId.ExecutedCreateItem) == 50, "Expected 50 individual creates.");
        Check(log.Count(CosmosEventId.BulkExecutionWithTransactionalBatch) == 0, "Expected no bulk/batch warning.");

        await using (var context = new BlogsContext())
        {
            Check(await context.Posts.CountAsync(p => p.Id >= 1000 && p.Id < 2000) == 50, "Expected 50 posts saved in bulk.");
        }

        // With the default AutoTransactionBehavior, the BulkExecutionWithTransactionalBatch warning is thrown as an error by default.
        await using (var context = new BulkContext())
        {
            context.AddRange(Enumerable.Range(2000, 3).Select(i => new Post { Id = i, BlogId = "blog3", Title = $"Post {i}" }));
            var thrown = false;
            try
            {
                await context.SaveChangesAsync();
            }
            catch (InvalidOperationException e) when (e.Message.Contains(nameof(CosmosEventId.BulkExecutionWithTransactionalBatch)))
            {
                thrown = true;
            }

            Check(thrown, "Expected bulk/batch warning to be thrown.");
        }

        // When batching is intended, the warning can be ignored; the posts are then saved in a transactional batch.
        var autoLog = new EventLog();
        await using (var context = new BulkContext(autoLog, ignoreBatchWarning: true))
        {
            context.AddRange(Enumerable.Range(2000, 3).Select(i => new Post { Id = i, BlogId = "blog3", Title = $"Post {i}" }));
            await context.SaveChangesAsync();
        }

        Check(autoLog.Count(CosmosEventId.ExecutedTransactionalBatch) == 1, "Expected the posts to be saved in a transactional batch.");

        Console.WriteLine("Bulk: 50 posts saved individually with bulk execution and AutoTransactionBehavior.Never.");
    }

    private static async Task SessionTokens()
    {
        #region SessionTokens
        string sessionToken;
        await using (var context = new SessionTokenContext())
        {
            context.Add(new Post { Id = 3000, BlogId = "blog4", Title = "Session" });
            await context.SaveChangesAsync();

            // Retrieve the session token for the default container, e.g. to return it to the client.
            sessionToken = context.Database.GetSessionToken();
        }

        // Later, possibly in a different application instance:
        await using (var context = new SessionTokenContext())
        {
            context.Database.UseSessionToken(sessionToken);
            var post = await context.Posts.SingleAsync(p => p.Id == 3000);
        }
        #endregion

        Check(!string.IsNullOrEmpty(sessionToken), "Expected a session token.");

        await using (var context = new SessionTokenContext())
        {
            context.Database.UseSessionTokens(new Dictionary<string, string> { ["Posts"] = sessionToken });
            context.Database.AppendSessionToken(sessionToken);
            context.Database.AppendSessionTokens(new Dictionary<string, string> { ["Posts"] = sessionToken });
            Check(context.Database.GetSessionTokens().ContainsKey("Posts"), "Expected a token for the Posts container.");
            Check(await context.Posts.CountAsync(p => p.Id == 3000) == 1, "Expected to read own write.");
        }

        await using (var context = new BlogsContext())
        {
            var threw = false;
            try
            {
                context.Database.GetSessionToken();
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Check(threw, "Expected GetSessionToken to throw in FullyAutomatic mode.");
        }

        Console.WriteLine("Session tokens: token round-tripped between contexts.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception("Check failed: " + message);
        }
    }
}

public class EventLog
{
    private readonly List<EventId> _events = new();

    public void Add(EventId eventId)
    {
        lock (_events)
        {
            _events.Add(eventId);
        }
    }

    public int Count(EventId eventId)
    {
        lock (_events)
        {
            return _events.Count(e => e.Id == eventId.Id);
        }
    }
}

public class Post
{
    public int Id { get; set; }
    public string BlogId { get; set; }
    public string Title { get; set; }
}

public class BlogsContext(EventLog log = null) : DbContext
{
    protected const string ConnectionString
        = "AccountEndpoint=https://localhost:8081/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";

    public DbSet<Post> Posts { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseCosmos(ConnectionString, databaseName: "SavingDB");
        }

        if (log != null)
        {
            optionsBuilder.LogTo(
                _ => { },
                (eventId, _) =>
                {
                    log.Add(eventId);
                    return false;
                });
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultContainer("Posts");
        modelBuilder.Entity<Post>().HasPartitionKey(p => p.BlogId);
    }
}

public class BulkContext(EventLog log = null, bool ignoreBatchWarning = false) : BlogsContext(log)
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        #region BulkExecutionAllowed
        optionsBuilder.UseCosmos(
            ConnectionString,
            databaseName: "SavingDB",
            options => options.BulkExecutionAllowed());
        #endregion

        if (ignoreBatchWarning)
        {
            optionsBuilder.ConfigureWarnings(w => w.Ignore(CosmosEventId.BulkExecutionWithTransactionalBatch));
        }

        base.OnConfiguring(optionsBuilder);
    }
}

public class SessionTokenContext : BlogsContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        #region SessionTokenManagementMode
        optionsBuilder.UseCosmos(
            ConnectionString,
            databaseName: "SavingDB",
            options => options.SessionTokenManagementMode(SessionTokenManagementMode.SemiAutomatic));
        #endregion

        base.OnConfiguring(optionsBuilder);
    }
}
