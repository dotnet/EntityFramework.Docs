using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace SqlServer.VectorSearch;

public static class VectorSearchSample
{
    public static async Task Run()
    {
        Console.WriteLine("=== Vector search ===");

        var queryVector = new SqlVector<float>(new float[] { 0.9f, 0.1f, 0f });

        await using (var context = new BlogContext())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();

            context.Blogs.AddRange(
                new Blog { Name = "EF Core", Embedding = new SqlVector<float>(new float[] { 1f, 0f, 0f }) },
                new Blog { Name = "SQL Server", Embedding = new SqlVector<float>(new float[] { 0f, 1f, 0f }) },
                new Blog { Name = "Cosmos DB", Embedding = new SqlVector<float>(new float[] { 0f, 0f, 1f }) });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            #region VectorDistance
            var topSimilarBlogs = await context.Blogs
                .OrderBy(b => EF.Functions.VectorDistance("cosine", b.Embedding, queryVector))
                .Take(3)
                .ToListAsync();
            #endregion

            Console.WriteLine(context.Blogs.ToQueryString());
            Console.WriteLine($"Most similar blog: {topSimilarBlogs[0].Name}");
            Console.WriteLine($"Embedding loaded by default: {topSimilarBlogs[0].Embedding.Length > 0}");

            #region ProjectEmbedding
            var blogEmbeddings = await context.Blogs
                .Select(b => new { b.Id, b.Embedding })
                .ToListAsync();
            #endregion

            Console.WriteLine($"Embedding loaded when projected: {blogEmbeddings[0].Embedding.Length > 0}");
        }

        await using (var context = new AutoLoadedBlogContext())
        {
            Console.WriteLine(context.Blogs.ToQueryString());
            var blog = await context.Blogs.OrderBy(b => b.Id).FirstAsync();
            Console.WriteLine($"Embedding loaded with IsAutoLoaded = true: {blog.Embedding.Length > 0}");
        }

        Console.WriteLine();
        Console.WriteLine("=== VECTOR_SEARCH() and hybrid search (SQL only) ===");

        await using (var context = new SearchContext())
        {
            Console.WriteLine(context.Database.GenerateCreateScript());

            await VectorSearch(context, queryVector);
            await VectorSearchWithFilter(context, queryVector);
            await ExactVectorSearch(context, queryVector);
            await HybridSearch(context, "veggies", queryVector);
        }
    }

    private static async Task VectorSearch(SearchContext context, SqlVector<float> queryVector)
    {
        #region VectorSearch
        var results = await context.Blogs
            .VectorSearch(b => b.Embedding, queryVector, "cosine")
            .OrderBy(r => r.Distance)
            .Take(5)
            .WithApproximate()
            .ToListAsync();

        foreach (var result in results)
        {
            Console.WriteLine($"Blog {result.Value.Id} with distance {result.Distance}");
        }
        #endregion
    }

    private static async Task VectorSearchWithFilter(SearchContext context, SqlVector<float> queryVector)
    {
        #region VectorSearchWithFilter
        var searchResults = await context.Blogs
            .VectorSearch(b => b.Embedding, queryVector, "cosine")
            .Where(r => r.Distance < 0.05)
            .OrderBy(r => r.Distance)
            .Select(r => new { Blog = r.Value, r.Distance })
            .Take(3)
            .WithApproximate()
            .ToListAsync();
        #endregion
    }

    private static async Task ExactVectorSearch(SearchContext context, SqlVector<float> queryVector)
    {
        #region ExactVectorSearch
        // Exact kNN search (no vector index used)
        var blogs = await context.Blogs
            .VectorSearch(b => b.Embedding, queryVector, "cosine")
            .OrderBy(r => r.Distance)
            .Take(5)
            .ToListAsync();
        #endregion
    }

    private static async Task<List<Article>> HybridSearch(SearchContext context, string queryText, SqlVector<float> queryVector)
    {
        #region HybridSearch
        const int k = 20;

        // 1. Full-text search: the top k articles, ordered by full-text rank
        var fullTextResults = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>(queryText, topN: k),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .OrderByDescending(r => r.Rank)
            .Select(r => r.Article)
            .ToListAsync();

        // 2. Vector (semantic) search: the top k articles, ordered by distance
        var vectorResults = await context.Articles
            .VectorSearch(a => a.Embedding, queryVector, "cosine")
            .OrderBy(r => r.Distance)
            .Select(r => r.Value)
            .Take(k)
            .WithApproximate()
            .ToListAsync();

        // 3. Reciprocal Rank Fusion (RRF): each list contributes 1 / (rrfConstant + rank) for every article it contains,
        // where rank is the article's 1-based position in that list.
        const int rrfConstant = 60;

        var results = fullTextResults
            .Select((article, index) => (Article: article, Score: 1.0 / (rrfConstant + index + 1)))
            .Concat(vectorResults.Select((article, index) => (Article: article, Score: 1.0 / (rrfConstant + index + 1))))
            .GroupBy(r => r.Article.Id)
            .Select(g => (g.First().Article, Score: g.Sum(r => r.Score)))
            .OrderByDescending(r => r.Score)
            .Take(10)
            .Select(r => r.Article)
            .ToList();
        #endregion

        return results;
    }
}
