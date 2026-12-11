using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Cosmos.Querying;

public static class CastsSample
{
    public static async Task Run()
    {
        Console.WriteLine();
        Console.WriteLine("Casts and conversions:");
        Console.WriteLine();

        await using (var context = new ProductsContext())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();

            context.AddRange(
                new Product { Id = 1, Category = "Pens", Code = "A-", Quantity = 10, Price = 3.5 },
                new Product { Id = 2, Category = "Pens", Code = "B-", Quantity = 3, Price = 12.25 });

            await context.SaveChangesAsync();
        }

        await using (var context = new ProductsContext())
        {
            #region NumericCasts
            var products = await context.Products
                .Where(p => (double)p.Quantity / 4 == 2.5)
                .ToListAsync();
            #endregion

            Console.WriteLine(context.Products.Where(p => (double)p.Quantity / 4 == 2.5).ToQueryString());
            Check(products.Single().Id == 1, "Expected product 1.");

            var halves = await context.Products.OrderBy(p => p.Id).Select(p => (double)p.Quantity / 4).ToListAsync();
            Console.WriteLine(context.Products.Select(p => (double)p.Quantity / 4).ToQueryString());
            Check(halves.SequenceEqual([2.5, 0.75]), "Expected server-side division.");

            #region StringConcatenation
            var labels = await context.Products
                .Where(p => "Qty: " + p.Quantity == "Qty: 10")
                .Select(p => p.Code + p.Quantity)
                .ToListAsync();
            #endregion

            Console.WriteLine(context.Products.Where(p => "Qty: " + p.Quantity == "Qty: 10").Select(p => p.Code + p.Quantity).ToQueryString());
            Check(labels.Single() == "A-10", "Expected concatenated label.");

            // Narrowing casts are removed and don't truncate on the server; use Math.Truncate instead.
            Check(await context.Products.CountAsync(p => (int)p.Price == 3) == 0, "Expected narrowing cast not to truncate.");
            Check(await context.Products.CountAsync(p => Math.Truncate(p.Price) == 3) == 1, "Expected Math.Truncate to truncate.");
            Check(await context.Products.CountAsync(p => Math.Floor(p.Price) == 3) == 1, "Expected Math.Floor to truncate.");
        }

        Console.WriteLine("Casts and conversions: translated and executed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception("Check failed: " + message);
        }
    }
}

public class Product
{
    public int Id { get; set; }
    public string Category { get; set; }
    public string Code { get; set; }
    public int Quantity { get; set; }
    public double Price { get; set; }
}

public class ProductsContext : DbContext
{
    public DbSet<Product> Products { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseCosmos(
            "AccountEndpoint=https://localhost:8081/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==",
            databaseName: "CastsDB");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Product>(b =>
        {
            b.ToContainer("Products");
            b.HasPartitionKey(p => p.Category);
        });
}
