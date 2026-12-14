using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SqlServer.TemporalTables;

public class Employee
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Position { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}

public class TemporalContext : DbContext
{
    public DbSet<Employee> Employees { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=EFTemporalTables;Trusted_Connection=True;ConnectRetryCount=0");

    #region VisiblePeriodColumns
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .Entity<Employee>()
            .ToTable(
                "Employees",
                b => b.IsTemporal(
                    b =>
                    {
                        b.HasPeriodStart(e => e.PeriodStart).IsHidden(false);
                        b.HasPeriodEnd(e => e.PeriodEnd).IsHidden(false);
                    }));
    }
    #endregion
}

public static class TemporalTablesSample
{
    public static async Task Run()
    {
        Console.WriteLine("=== Temporal tables with visible period columns ===");

        await using var context = new TemporalContext();
        Console.WriteLine(context.Database.GenerateCreateScript());

        await context.Database.EnsureDeletedAsync();
        await context.Database.EnsureCreatedAsync();

        var employee = new Employee { Name = "Rainbow Dash", Position = "Wonderbolt Trainee" };
        context.Add(employee);
        await context.SaveChangesAsync();

        employee.Position = "Wonderbolt";
        await context.SaveChangesAsync();

        var hiddenColumns = await context.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID('Employees') AND is_hidden = 1")
            .SingleAsync();
        Console.WriteLine($"Hidden columns in Employees: {hiddenColumns}");

        // With visible period columns, SELECT * returns them as well.
        var periodStart = await context.Database
            .SqlQueryRaw<DateTime>("SELECT TOP(1) [PeriodStart] AS [Value] FROM (SELECT * FROM [Employees]) AS [e]")
            .SingleAsync();
        Console.WriteLine($"PeriodStart from SELECT *: {periodStart:O}");

        var history = await context.Employees
            .TemporalAll()
            .OrderBy(e => e.PeriodStart)
            .Select(e => new { e.Position, e.PeriodStart, e.PeriodEnd })
            .ToListAsync();

        foreach (var row in history)
        {
            Console.WriteLine($"  {row.Position} from {row.PeriodStart:O} to {row.PeriodEnd:O}");
        }

        Console.WriteLine();
    }
}
