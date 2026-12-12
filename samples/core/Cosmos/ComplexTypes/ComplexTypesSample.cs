using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore;

namespace Cosmos.ComplexTypes;

public static class ComplexTypesSample
{
    public static async Task Run()
    {
        Console.WriteLine();
        Console.WriteLine("Complex types:");
        Console.WriteLine();

        await using (var context = new OrdersContext())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
        }

        #region SaveComplexTypes
        await using (var context = new OrdersContext())
        {
            context.Add(
                new Order
                {
                    Id = 1,
                    CustomerId = "alice",
                    ShippingAddress = new Address { Street = "221 B Baker St", City = "London" },
                    BillingAddress = new Address { Street = "221 B Baker St", City = "London" },
                    Lines =
                    [
                        new OrderLine { Sku = "BOOK-1", Quantity = 2 },
                        new OrderLine { Sku = "PEN-7", Quantity = 10 }
                    ]
                });

            await context.SaveChangesAsync();
        }
        #endregion

        await using (var context = new OrdersContext())
        {
            context.Add(
                new Order
                {
                    Id = 2,
                    CustomerId = "bob",
                    ShippingAddress = new Address { Street = "11 Wall Street", City = "New York" },
                    BillingAddress = new Address { Street = "1 Main Street", City = "Boston" },
                    Lines = [new OrderLine { Sku = "PEN-7", Quantity = 1 }]
                });

            await context.SaveChangesAsync();

            var container = context.Database.GetCosmosClient().GetContainer("ComplexTypesDB", "Orders");
            using var response = await container.ReadItemStreamAsync("1", new PartitionKey("alice"));
            using var document = await JsonDocument.ParseAsync(response.Content);
            Console.WriteLine(JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true }));

            var root = document.RootElement;
            Check(root.GetProperty("ShippingAddress").GetProperty("City").GetString() == "London", "Expected nested object.");
            Check(root.GetProperty("Lines").GetArrayLength() == 2, "Expected nested array.");
        }

        await using (var context = new OrdersContext())
        {
            #region QueryComplexTypes
            var londonOrders = await context.Orders
                .Where(o => o.ShippingAddress.City == "London")
                .ToListAsync();

            var penOrders = await context.Orders
                .Where(o => o.Lines.Any(l => l.Sku == "PEN-7" && l.Quantity >= 5))
                .ToListAsync();

            var sameAddressOrders = await context.Orders
                .Where(o => o.ShippingAddress == o.BillingAddress)
                .ToListAsync();
            #endregion

            Console.WriteLine(context.Orders.Where(o => o.ShippingAddress == o.BillingAddress).ToQueryString());

            Check(londonOrders.Single().Id == 1, "Expected order 1 shipped to London.");
            Check(londonOrders.Single().Lines.Count == 2, "Expected lines to be materialized.");
            Check(penOrders.Single().Id == 1, "Expected order 1 with 10 pens.");
            Check(sameAddressOrders.Single().Id == 1, "Expected order 1 with the same addresses.");

            var cities = await context.Orders.Select(o => o.ShippingAddress).ToListAsync();
            Check(cities.Count == 2, "Expected to project complex type.");
        }

        #region UpdateComplexTypes
        await using (var context = new OrdersContext())
        {
            var order = await context.Orders.SingleAsync(o => o.Id == 1);

            order.ShippingAddress.City = "Cambridge";
            order.Lines.Add(new OrderLine { Sku = "INK-3", Quantity = 1 });

            await context.SaveChangesAsync();
        }
        #endregion

        await using (var context = new OrdersContext())
        {
            var order = await context.Orders.SingleAsync(o => o.Id == 1);
            Check(order.ShippingAddress.City == "Cambridge", "Expected updated city.");
            Check(order.Lines.Count == 3 && order.Lines[2].Sku == "INK-3", "Expected added line.");
        }

        Console.WriteLine("Complex types: saved, queried and updated.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception("Check failed: " + message);
        }
    }
}

#region ComplexTypesModel
public class Order
{
    public int Id { get; set; }
    public string CustomerId { get; set; }
    public Address ShippingAddress { get; set; }
    public Address BillingAddress { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
}

public class Address
{
    public string Street { get; set; }
    public string City { get; set; }
}

public class OrderLine
{
    public string Sku { get; set; }
    public int Quantity { get; set; }
}
#endregion

public class OrdersContext : DbContext
{
    public DbSet<Order> Orders { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseCosmos(
            "AccountEndpoint=https://localhost:8081/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==",
            databaseName: "ComplexTypesDB");

    #region ComplexTypesConfiguration
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Order>(b =>
        {
            b.ToContainer("Orders");
            b.HasPartitionKey(o => o.CustomerId);

            b.ComplexProperty(o => o.ShippingAddress);
            b.ComplexProperty(o => o.BillingAddress);
            b.ComplexCollection(o => o.Lines);
        });
    #endregion
}
