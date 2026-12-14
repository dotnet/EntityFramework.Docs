using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SqlServer.Functions;

public class Setting
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Value { get; set; }
    public string IsEnabled { get; set; }
}

public class FunctionsContext : DbContext
{
    public DbSet<Setting> Settings { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=EFFunctions;Trusted_Connection=True;ConnectRetryCount=0");
}

public static class ParseSample
{
    public static async Task Run()
    {
        Console.WriteLine("=== Parse translations ===");

        await using var context = new FunctionsContext();
        await context.Database.EnsureDeletedAsync();
        await context.Database.EnsureCreatedAsync();

        context.Settings.AddRange(
            new Setting { Name = "MaxConnections", Value = "100", IsEnabled = "true" },
            new Setting { Name = "Timeout", Value = "30", IsEnabled = "false" });
        await context.SaveChangesAsync();

        var largeSettings = await context.Settings
            .Where(s => int.Parse(s.Value) > 50)
            .ToListAsync();

        Console.WriteLine($"int.Parse: {string.Join(", ", largeSettings.Select(s => s.Name))}");

        var enabledSettings = await context.Settings
            .Where(s => bool.Parse(s.IsEnabled))
            .ToListAsync();
        Console.WriteLine($"bool.Parse: {string.Join(", ", enabledSettings.Select(s => s.Name))}");

        var numeric = context.Settings.Where(s => s.Name == "Timeout");
        Console.WriteLine($"byte.Parse: {await numeric.Select(s => byte.Parse(s.Value)).SingleAsync()}");
        Console.WriteLine($"short.Parse: {await numeric.Select(s => short.Parse(s.Value)).SingleAsync()}");
        Console.WriteLine($"long.Parse: {await numeric.Select(s => long.Parse(s.Value)).SingleAsync()}");
        Console.WriteLine($"decimal.Parse: {await numeric.Select(s => decimal.Parse(s.Value)).SingleAsync()}");
        Console.WriteLine($"double.Parse: {await numeric.Select(s => double.Parse(s.Value)).SingleAsync()}");
        Console.WriteLine($"float.Parse: {await numeric.Select(s => float.Parse(s.Value)).SingleAsync()}");

        Console.WriteLine(context.Settings.Where(s => int.Parse(s.Value) > 50).ToQueryString());
        foreach (var sql in new[]
                 {
                     numeric.Select(s => bool.Parse(s.IsEnabled)).ToQueryString(),
                     numeric.Select(s => byte.Parse(s.Value)).ToQueryString(),
                     numeric.Select(s => short.Parse(s.Value)).ToQueryString(),
                     numeric.Select(s => long.Parse(s.Value)).ToQueryString(),
                     numeric.Select(s => decimal.Parse(s.Value)).ToQueryString(),
                     numeric.Select(s => double.Parse(s.Value)).ToQueryString(),
                     numeric.Select(s => float.Parse(s.Value)).ToQueryString()
                 })
        {
            Console.WriteLine(sql.Split('\n')[0]);
        }

        Console.WriteLine();
    }
}
