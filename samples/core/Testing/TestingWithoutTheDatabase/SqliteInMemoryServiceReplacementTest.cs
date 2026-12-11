using System;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using EF.Testing.BloggingWebApi;
using EF.Testing.BusinessLogic;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EF.Testing.UnitTests;

public class SqliteInMemoryServiceReplacementTest : IDisposable
{
    private readonly DbConnection _connection;
    private readonly ServiceProvider _serviceProvider;

    public SqliteInMemoryServiceReplacementTest()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        #region ReplaceProvider
        var services = new ServiceCollection();

        // Register the application's services, including BloggingContext configured to use SQL Server
        new Startup(new ConfigurationBuilder().Build()).ConfigureServices(services);

        // Replace the SQL Server registration with one that uses SQLite in-memory
        services.RemoveDbContext<BloggingContext>();
        services.AddDbContext<BloggingContext>(b => b.UseSqlite(_connection));
        #endregion

        _serviceProvider = services.BuildServiceProvider();

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BloggingContext>();
        context.Database.EnsureCreated();
        context.AddRange(
            new Blog { Name = "Blog1", Url = "http://blog1.com" },
            new Blog { Name = "Blog2", Url = "http://blog2.com" });
        context.SaveChanges();
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task GetBlogFromRepository()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBloggingRepository>();

        var blog = await repository.GetBlogByNameAsync("Blog2");

        Assert.Equal("http://blog2.com", blog.Url);
        Assert.Equal(
            "Microsoft.EntityFrameworkCore.Sqlite",
            scope.ServiceProvider.GetRequiredService<BloggingContext>().Database.ProviderName);
    }
}
