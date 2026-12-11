using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SqlServer.Indexes;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Category { get; set; }
}

public class ProductContextV1 : DbContext
{
    public DbSet<Product> Products { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=EFChangingIndex;Trusted_Connection=True;ConnectRetryCount=0");

    #region IndexBefore
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().Property(p => p.Name).HasMaxLength(100);
        modelBuilder.Entity<Product>().Property(p => p.Category).HasMaxLength(100);

        modelBuilder.Entity<Product>().HasIndex(p => p.Name);
    }
    #endregion
}

public class ProductContextV2 : ProductContextV1
{
    #region IndexAfter
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().Property(p => p.Name).HasMaxLength(100);
        modelBuilder.Entity<Product>().Property(p => p.Category).HasMaxLength(100);

        modelBuilder.Entity<Product>().HasIndex(p => new { p.Name, p.Category }).HasDatabaseName("IX_Products_Name");
    }
    #endregion
}

public class ProductContextV3 : ProductContextV1
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().Property(p => p.Name).HasMaxLength(100);
        modelBuilder.Entity<Product>().Property(p => p.Category).HasMaxLength(200);

        modelBuilder.Entity<Product>().HasIndex(p => new { p.Name, p.Category }).HasDatabaseName("IX_Products_Name");
    }
}

public static class ChangingIndexSample
{
    public static async Task Run()
    {
        Console.WriteLine("=== Changing an index ===");

        await using var v1 = new ProductContextV1();
        await v1.Database.EnsureDeletedAsync();
        await v1.Database.EnsureCreatedAsync();

        await using var v2 = new ProductContextV2();
        await Migrate(v1, v2);

        // Altering an indexed column requires dropping the index first, so DROP_EXISTING isn't used.
        await using var v3 = new ProductContextV3();
        await Migrate(v2, v3);

        Console.WriteLine();
    }

    // Computes the migration operations between the two models, as 'dotnet ef migrations add' would, and executes them.
    private static async Task Migrate(DbContext from, DbContext to)
    {
        var operations = to.GetService<IMigrationsModelDiffer>().GetDifferences(
            from.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            to.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        foreach (var command in to.GetService<IMigrationsSqlGenerator>().Generate(operations, to.GetService<IDesignTimeModel>().Model))
        {
            Console.WriteLine(command.CommandText);
            await to.Database.ExecuteSqlRawAsync(command.CommandText);
        }

        Console.WriteLine();
    }
}
