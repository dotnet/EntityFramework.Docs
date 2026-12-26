using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFModeling.GeneratedProperties.FluentAPI.ValueGeneratedOnAddOrUpdateWithPropertySaveBehavior;

internal class MyContext : DbContext
{
    public DbSet<Blog> Blogs { get; set; }

    #region ValueGeneratedOnAddOrUpdateWithPropertySaveBehavior
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var lastUpdated = modelBuilder.Entity<Blog>().Property(b => b.LastUpdated)
            .ValueGeneratedOnAddOrUpdate()
            .Metadata;

        lastUpdated.SetBeforeSaveBehavior(PropertySaveBehavior.Save);
        lastUpdated.SetAfterSaveBehavior(PropertySaveBehavior.Save);
    }
    #endregion
}

public class Blog
{
    public int BlogId { get; set; }
    public string Url { get; set; }
    public DateTime LastUpdated { get; set; }
}