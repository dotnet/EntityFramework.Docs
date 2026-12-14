using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace SqlServer.VectorSearch;

public class Blog
{
    public int Id { get; set; }
    public string Name { get; set; }

    [Column(TypeName = "vector(3)")]
    public SqlVector<float> Embedding { get; set; }
}

public class Article
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Contents { get; set; }

    [Column(TypeName = "vector(3)")]
    public SqlVector<float> Embedding { get; set; }
}

// Executed against the database; doesn't use VECTOR_SEARCH() or full-text search.
public class BlogContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(
            @"Server=(localdb)\mssqllocaldb;Database=EFVectorSearch;Trusted_Connection=True;ConnectRetryCount=0",
            o => o.UseCompatibilityLevel(170));
}

public class AutoLoadedBlogContext : BlogContext
{
    #region AutoLoaded
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Blog>()
            .Property(b => b.Embedding)
            .Metadata.IsAutoLoaded = true;
    }
    #endregion
}

// VECTOR_SEARCH() and full-text search aren't supported by all SQL Server editions and versions (e.g. LocalDB),
// so queries using this context are only printed and not executed.
public class SearchContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }
    public DbSet<Article> Articles { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder
            .UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=master;Trusted_Connection=True;ConnectRetryCount=0")
            .AddInterceptors(new DryRunInterceptor());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        #region VectorIndex
        modelBuilder.Entity<Blog>()
            .HasVectorIndex(b => b.Embedding)
            .HasMetric("cosine");
        #endregion

        modelBuilder.Entity<Article>()
            .HasVectorIndex(a => a.Embedding)
            .HasMetric("cosine");

        modelBuilder.Entity<Article>()
            .HasFullTextIndex(a => new { a.Title, a.Contents })
            .UseKeyIndex("PK_Articles");
    }
}
