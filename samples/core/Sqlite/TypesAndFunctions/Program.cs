using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EFCore.Sqlite.TypesAndFunctions;

public static class Program
{
    public static async Task Main()
    {
        await using var context = new SensorContext();
        await context.Database.EnsureDeletedAsync();
        await context.Database.EnsureCreatedAsync();

        #region HalfRoundTrip
        context.Add(
            new Reading
            {
                Sensor = "Greenhouse",
                RecordedAt = new TimeOnly(15, 20, 30),
                RequiresReview = true,
                Temperature = (Half)21.5,
                Calibration = new Calibration { Offset = (Half)(-0.25) }
            });
        context.Add(
            new Reading
            {
                Sensor = "Cellar",
                RecordedAt = new TimeOnly(9, 0),
                Temperature = (Half)12.25,
                Calibration = new Calibration { Offset = (Half)0.5 }
            });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var warmReadings = await context.Readings
            .Where(r => r.Temperature > (Half)20)
            .ToListAsync();
        #endregion

        var warm = warmReadings.Single();
        Console.WriteLine($"{warm.Sensor}: {warm.Temperature} (offset {warm.Calibration.Offset})");
        Check(warm.Temperature == (Half)21.5 && warm.Calibration.Offset == (Half)(-0.25));

        #region TimeOnlyComponents
        var afternoonReadings = await context.Readings
            .Where(r => r.RecordedAt.Hour >= 12 && r.RecordedAt.Minute == 20 && r.RecordedAt.Second == 30)
            .Select(r => r.Sensor)
            .ToListAsync();
        #endregion

        Console.WriteLine($"Afternoon readings: {string.Join(", ", afternoonReadings)}");
        Check(afternoonReadings.Single() == "Greenhouse");

        #region PartialIndexQuery
        var readingsToReview = await context.Readings
            .Where(r => r.RequiresReview)
            .OrderBy(r => r.RecordedAt)
            .ToListAsync();
        #endregion

        Check(readingsToReview.Single().Sensor == "Greenhouse");

        // Microsoft.Data.Sqlite also binds and reads Half values directly.
        var connection = (SqliteConnection)context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT $value";
        command.Parameters.AddWithValue("$value", (Half)3.5);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        Console.WriteLine($"ADO.NET Half: {reader.GetFieldValue<Half>(0)} (stored as {reader.GetDataTypeName(0)})");
        Check(reader.GetFieldValue<Half>(0) == (Half)3.5);
    }

    private static void Check(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Unexpected result.");
        }
    }
}

public class SensorContext : DbContext
{
    public DbSet<Reading> Readings => Set<Reading>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder
            .UseSqlite("Data Source=sensors.db")
            .LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Reading>().ComplexProperty(r => r.Calibration, b => b.ToJson());

        #region PartialIndex
        modelBuilder.Entity<Reading>()
            .HasIndex(r => r.RecordedAt)
            .HasFilter("\"RequiresReview\"");
        #endregion
    }
}

#region Reading
public class Reading
{
    public int Id { get; set; }
    public required string Sensor { get; set; }
    public TimeOnly RecordedAt { get; set; }
    public bool RequiresReview { get; set; }
    public Half Temperature { get; set; }
    public required Calibration Calibration { get; set; }
}

public class Calibration
{
    public Half Offset { get; set; }
}
#endregion
