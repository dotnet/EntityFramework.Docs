using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace EFModeling.ComplexTypes;

#region InheritanceModel
public abstract class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }

    // A complex property declared on the base type.
    public required Address Address { get; set; }
}

public class Wholesaler : Supplier
{
    // A complex collection declared on a derived type.
    public List<Address> Warehouses { get; set; } = new();
}

public class Manufacturer : Supplier
{
    // An optional complex property declared on a derived type.
    public Address? Factory { get; set; }
}
#endregion

public abstract class SupplierContextBase : DbContext
{
    public DbSet<Supplier> Suppliers { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(
            $@"Server=(localdb)\mssqllocaldb;Database=EFComplexTypes{GetType().Name};Trusted_Connection=True;ConnectRetryCount=0");
}

public class TptSupplierContext : SupplierContextBase
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        #region ComplexTypesWithTpt
        modelBuilder.Entity<Supplier>(b =>
        {
            b.UseTptMappingStrategy();
            b.ComplexProperty(s => s.Address, c => c.ToJson());
        });

        modelBuilder.Entity<Wholesaler>()
            .ComplexCollection(w => w.Warehouses, b => b.ToJson());

        modelBuilder.Entity<Manufacturer>()
            .ComplexProperty(m => m.Factory);
        #endregion
    }
}

public class TpcSupplierContext : SupplierContextBase
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        #region ComplexTypesWithTpc
        modelBuilder.Entity<Supplier>(b =>
        {
            b.UseTpcMappingStrategy();
            b.ComplexProperty(s => s.Address);
        });

        modelBuilder.Entity<Wholesaler>()
            .ComplexCollection(w => w.Warehouses, b => b.ToJson());

        modelBuilder.Entity<Manufacturer>()
            .ComplexProperty(m => m.Factory, b => b.ToJson());
        #endregion
    }
}

public static class InheritanceSample
{
    public static async Task Run()
    {
        await Run(new TptSupplierContext());
        await Run(new TpcSupplierContext());
    }

    private static async Task Run(SupplierContextBase context)
    {
        await using (context)
        {
            Console.WriteLine($"Complex types with {context.GetType().Name}:");

            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
            Console.WriteLine(context.Database.GenerateCreateScript());

            context.AddRange(
                new Wholesaler
                {
                    Name = "Northwind",
                    Address = new Address { Line1 = "1 Main St", City = "Seattle", Country = "US", PostCode = "98101" },
                    Warehouses =
                    {
                        new Address { Line1 = "10 Dock Rd", City = "Tacoma", Country = "US", PostCode = "98402" }
                    }
                },
                new Manufacturer
                {
                    Name = "Contoso",
                    Address = new Address { Line1 = "2 High St", City = "London", Country = "UK", PostCode = "EC1A 1BB" },
                    Factory = new Address { Line1 = "3 Mill Ln", City = "Leeds", Country = "UK", PostCode = "LS1 1AA" }
                });

            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var ukSuppliers = await context.Suppliers
                .Where(s => s.Address.Country == "UK")
                .Select(s => s.Name)
                .ToListAsync();

            var wholesaler = await context.Suppliers.OfType<Wholesaler>().SingleAsync();
            var manufacturer = await context.Suppliers.OfType<Manufacturer>().SingleAsync();

            Console.WriteLine($"UK suppliers: {string.Join(", ", ukSuppliers)}");
            Console.WriteLine($"{wholesaler.Name} warehouses: {string.Join(", ", wholesaler.Warehouses.Select(w => w.City))}");
            Console.WriteLine($"{manufacturer.Name} factory: {manufacturer.Factory?.City}");
            Console.WriteLine();

            if (ukSuppliers.Single() != "Contoso"
                || wholesaler.Address.City != "Seattle"
                || wholesaler.Warehouses.Single().City != "Tacoma"
                || manufacturer.Factory?.City != "Leeds")
            {
                throw new InvalidOperationException("Unexpected results.");
            }
        }
    }
}
