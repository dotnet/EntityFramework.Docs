#nullable enable

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ConfigureDbContextSample;

public class BlogContext : DbContext
{
    public BlogContext(DbContextOptions<BlogContext> options) : base(options)
    {
    }

    public DbSet<Blog> Blogs => Set<Blog>();
}

public class Blog
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public string? Content { get; set; }
}

public static class ConfigureDbContextSample
{
    public static void Run()
    {
        BasicConfigureDbContextExample();
        ProviderSpecificConfigurationExample();
        ConfigurationCompositionExample();
        RemoveDbContextExample();
        RemoveDbContextConfigurationOnlyExample();
        PooledFactoryWithConfigureDbContextExample();
    }

    private static void BasicConfigureDbContextExample()
    {
        Console.WriteLine("=== Basic ConfigureDbContext Example ===");
        
        #region BasicConfigureDbContext
        var services = new ServiceCollection();

        services.ConfigureDbContext<BlogContext>(options =>
            options.EnableSensitiveDataLogging()
                   .EnableDetailedErrors());

        services.AddDbContext<BlogContext>(options =>
            options.UseInMemoryDatabase("BasicExample"));
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BlogContext>();
        
        Console.WriteLine($"Context configured with provider: {context.Database.ProviderName}");
        Console.WriteLine();
    }

    private static void ProviderSpecificConfigurationExample()
    {
        Console.WriteLine("=== Provider-Specific Configuration Example ===");
        
        #region ProviderSpecificConfiguration
        var services = new ServiceCollection();

        services.ConfigureDbContext<BlogContext>(options =>
            options.UseSqlServer(sqlOptions => 
                sqlOptions.EnableRetryOnFailure()));

        services.AddDbContext<BlogContext>(options =>
            options.UseSqlServer("connectionString"));
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        Console.WriteLine("Provider-specific configuration applied");
        Console.WriteLine();
    }

    private static void ConfigurationCompositionExample()
    {
        Console.WriteLine("=== Configuration Composition Example ===");
        
        #region ConfigurationComposition
        var services = new ServiceCollection();

        services.ConfigureDbContext<BlogContext>(options =>
            options.LogTo(Console.WriteLine));

        services.AddDbContext<BlogContext>(options =>
            options.UseInMemoryDatabase("CompositionExample"));

        services.ConfigureDbContext<BlogContext>(options =>
            options.EnableSensitiveDataLogging());
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BlogContext>();
        
        Console.WriteLine($"Context configured with provider: {context.Database.ProviderName}");
        Console.WriteLine();
    }

    private static void RemoveDbContextExample()
    {
        Console.WriteLine("=== RemoveDbContext Example ===");

        var services = new ServiceCollection();
        services.AddDbContext<BlogContext>(options =>
            options.UseSqlServer("connectionString"));

        #region RemoveDbContext
        services.RemoveDbContext<BlogContext>();

        services.AddDbContext<BlogContext>(options =>
            options.UseInMemoryDatabase("RemoveDbContextExample"));
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BlogContext>();

        Console.WriteLine($"Context configured with provider: {context.Database.ProviderName}");
        Console.WriteLine();
    }

    private static void RemoveDbContextConfigurationOnlyExample()
    {
        Console.WriteLine("=== RemoveDbContext Configuration Only Example ===");

        var services = new ServiceCollection();
        services.AddDbContext<BlogContext>(options =>
            options.UseSqlServer("connectionString"));

        #region RemoveDbContextConfigurationOnly
        services.RemoveDbContext<BlogContext>(removeConfigurationOnly: true);

        services.ConfigureDbContext<BlogContext>(options =>
            options.UseInMemoryDatabase("RemoveDbContextConfigurationOnlyExample"));
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BlogContext>();

        Console.WriteLine($"Context configured with provider: {context.Database.ProviderName}");
        Console.WriteLine();
    }

    private static void PooledFactoryWithConfigureDbContextExample()
    {
        Console.WriteLine("=== Pooled Factory with ConfigureDbContext Example ===");

        #region PooledFactoryWithConfigureDbContext
        var services = new ServiceCollection();

        services.AddPooledDbContextFactory<BlogContext>();

        services.ConfigureDbContext<BlogContext>(options =>
            options.UseInMemoryDatabase("PooledFactoryExample"));
        #endregion

        var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<IDbContextFactory<BlogContext>>();
        using var context = factory.CreateDbContext();

        Console.WriteLine($"Context configured with provider: {context.Database.ProviderName}");
        Console.WriteLine();
    }
}