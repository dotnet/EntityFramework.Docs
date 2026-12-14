using Microsoft.EntityFrameworkCore;

namespace SqlServer.FullTextSearch;

public class Article
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Contents { get; set; }
}

public class FullTextSearchContext : DbContext
{
    public DbSet<Article> Articles { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        // SQL Server LocalDB doesn't support full-text search, so queries are only printed and not executed.
        => optionsBuilder
            .UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=master;Trusted_Connection=True;ConnectRetryCount=0")
            .AddInterceptors(new DryRunInterceptor());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasFullTextCatalog("ftCatalog");

        modelBuilder.Entity<Article>()
            .HasFullTextIndex(a => new { a.Title, a.Contents })
            .UseKeyIndex("PK_Articles")
            .UseCatalog("ftCatalog");
    }
}
